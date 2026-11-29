package main

import (
	"bufio"
	"encoding/json"
	"fmt"
	"net"
	"net/url"
	"os"
	"sort"
	"strings"
	"sync"
	"sync/atomic"
	"time"

	"github.com/miekg/dns"
)

import "C"

const (
	TYPE_REST = iota
	TYPE_LIST
	TYPE_LISN
	TYPE_CDNS
	TYPE_ODNS
	TYPE_BLKC
	TYPE_FDNS
	TYPE_RELOAD
	TYPE_STATS
	TYPE_STATS_RESET
)

var (
	Path     string
	Listen   string
	ChinaDNS string
	OtherDNS string

	// BlockPath is a hosts/plain-domain list whose entries (and everything under them) answer
	// NXDOMAIN. It replaces writing tens of thousands of lines into the Windows hosts file, where
	// the resolver scans the file for every lookup.
	BlockPath string

	// Block is keyed by FQDN, so a lookup walks the labels of the name and stops at the first hit:
	// the cost does not grow with the size of the list. Replaced wholesale by a reload, see blockMu.
	Block = map[string]struct{}{}

	// blockMu guards Block: a reload swaps the whole map while queries are being served
	blockMu sync.RWMutex

	// FallbackDNS answers when the configured upstreams fail, which happens as soon as the tunnel
	// cannot carry traffic. Without it the whole machine loses DNS, because every lookup comes here.
	FallbackDNS []string

	CDNS = dns.Client{}
	ODNS = dns.Client{}
	FBC  = dns.Client{Net: "udp", Timeout: 3 * time.Second}

	fallbackUses atomic.Int64

	mux       *dns.ServeMux  = nil
	tcpSocket net.Listener   = nil
	udpSocket net.PacketConn = nil
)

// aiodns_dial: TYPE_BLKC hands over the block list path, TYPE_FDNS a comma separated fallback list,
// empty string turns either off

//export aiodns_dial
func aiodns_dial(name int, value *C.char) bool {
	switch name {
	case TYPE_REST:
		Path = ""
		Listen = ""
		ChinaDNS = ""
		OtherDNS = ""
		BlockPath = ""
		FallbackDNS = nil
		setBlockList(map[string]struct{}{})
		// counters describe the current tunnel session, not every session since the app started
		resetStats()
	case TYPE_LIST:
		Path = C.GoString(value)
	case TYPE_BLKC:
		BlockPath = C.GoString(value)
	case TYPE_RELOAD:
		// the list changed on disk after a refresh; re-read it without stopping the tunnel
		loadBlockList(BlockPath)
	case TYPE_STATS:
		// write a snapshot for the window: counters, top blocked names and the recent queries
		dumpStats(C.GoString(value))
	case TYPE_STATS_RESET:
		resetStats()
	case TYPE_FDNS:
		FallbackDNS = nil
		for _, s := range strings.Split(C.GoString(value), ",") {
			if s = strings.TrimSpace(s); s != "" {
				FallbackDNS = append(FallbackDNS, s)
			}
		}
	case TYPE_LISN:
		Listen = C.GoString(value)
	case TYPE_CDNS:
		{
			info, err := url.Parse(C.GoString(value))
			if err != nil {
				fmt.Printf("[aiodns][dial] url.Parse: %v\n", err)
				return false
			}

			switch info.Scheme {
			case "tls":
				CDNS.Net = "tcp-tls"
			default:
				CDNS.Net = "tcp"
			}

			ChinaDNS = info.Host
		}
	case TYPE_ODNS:
		{
			info, err := url.Parse(C.GoString(value))
			if err != nil {
				fmt.Printf("[aiodns][dial] url.Parse: %v\n", err)
				return false
			}

			switch info.Scheme {
			case "tls":
				ODNS.Net = "tcp-tls"
			default:
				ODNS.Net = "tcp"
			}

			OtherDNS = info.Host
		}
	default:
		return false
	}

	return true
}

//export aiodns_init
func aiodns_init() bool {
	// a missing or broken block list must never stop DNS: the machine would lose all name resolution
	loadBlockList(BlockPath)

	mux = dns.NewServeMux()
	if Path != "" {
		file, err := os.Open(Path)
		if err != nil {
			fmt.Printf("[aiodns][init] os.Open: %v\n", err)
			return false
		}
		defer file.Close()

		scan := bufio.NewScanner(file)
		for scan.Scan() {
			mux.HandleFunc(dns.Fqdn(strings.TrimSpace(scan.Text())), handleChinaDNS)
		}
	}
	mux.HandleFunc("in-addr.arpa.", handleServerName)
	mux.HandleFunc(".", handleOtherDNS)

	var err error

	tcpSocket, err = net.Listen("tcp", Listen)
	if err != nil {
		fmt.Printf("[aiodns][init] net.Listen: %v\n", err)
		return false
	}

	udpSocket, err = net.ListenPacket("udp", Listen)
	if err != nil {
		fmt.Printf("[aiodns][init] net.ListenPacket: %v\n", err)
		return false
	}

	go dns.ActivateAndServe(tcpSocket, nil, mux)
	go dns.ActivateAndServe(nil, udpSocket, mux)

	fmt.Println("[aiodns] Started")
	return true
}

//export aiodns_free
func aiodns_free() {
	if tcpSocket != nil {
		tcpSocket.Close()
		tcpSocket = nil
	}

	if udpSocket != nil {
		udpSocket.Close()
		udpSocket = nil
	}

	mux = nil
}

// loadBlockList fills Block from a hosts / plain domain list. An unreadable or empty list is only
// logged: blocking is a bonus and must never cost the machine its name resolution.
func loadBlockList(path string) {
	next := map[string]struct{}{}
	if path == "" {
		setBlockList(next)
		return
	}

	file, err := os.Open(path)
	if err != nil {
		fmt.Printf("[aiodns][block] os.Open: %v\n", err)
		setBlockList(next)
		return
	}
	defer file.Close()

	scan := bufio.NewScanner(file)
	scan.Buffer(make([]byte, 0, 64*1024), 1024*1024)
	for scan.Scan() {
		line := strings.ToLower(strings.TrimSpace(scan.Text()))
		if line == "" || line[0] == '#' || line[0] == '!' || line[0] == ';' {
			continue
		}

		// hosts syntax: "0.0.0.0 ads.example.com"
		if fields := strings.Fields(line); len(fields) >= 2 {
			if net.ParseIP(fields[0]) == nil {
				continue
			}
			line = fields[1]
		}

		next[dns.Fqdn(line)] = struct{}{}
	}

	if err := scan.Err(); err != nil {
		fmt.Printf("[aiodns][block] scan: %v\n", err)
	}

	setBlockList(next)
	fmt.Printf("[aiodns] Block list: %d domains\n", len(next))
}

// setBlockList swaps the whole map: readers hold a read lock, so a reload never shows a half filled list.
func setBlockList(next map[string]struct{}) {
	blockMu.Lock()
	Block = next
	blockMu.Unlock()
}

// isBlocked walks the labels: ads.example.com checks ads.example.com, example.com, com. The map is
// keyed by name, so the cost per lookup stays the same however long the list is.
func isBlocked(name string) bool {
	blockMu.RLock()
	defer blockMu.RUnlock()

	if len(Block) == 0 {
		return false
	}

	name = strings.ToLower(name)
	for off, end := 0, false; !end; off, end = dns.NextLabel(name, off) {
		if _, ok := Block[name[off:]]; ok {
			return true
		}
	}

	return false
}

func blockedQuery(m *dns.Msg) bool {
	return len(m.Question) > 0 && isBlocked(m.Question[0].Name)
}

// exchangeWithFallback answers from the primary upstream and, when that fails, from the resolvers
// passed with TYPE_FDNS. The upstream of this service is usually routed through the tunnel; when the
// tunnel cannot carry traffic every lookup failed and the machine had no DNS at all.
func exchangeWithFallback(c *dns.Client, m *dns.Msg, primary string) (*dns.Msg, error) {
	r, err := exchange(c, m, primary)
	if err == nil {
		return r, nil
	}

	for _, addr := range FallbackDNS {
		// a fallback that points back at this listener would loop until every query times out
		if addr == primary || isThisListener(addr) {
			continue
		}

		fr, ferr := exchange(&FBC, m, addr)
		if ferr != nil {
			continue
		}

		if n := fallbackUses.Add(1); n == 1 || n%50 == 0 {
			fmt.Printf("[aiodns] %s failed, %d answer(s) taken from fallback %s\n", primary, n, addr)
		}

		return fr, nil
	}

	return r, err
}

func isThisListener(addr string) bool {
	ah, ap, err := net.SplitHostPort(addr)
	if err != nil {
		return false
	}

	lh, lp, err := net.SplitHostPort(Listen)
	if err != nil {
		return false
	}

	return ap == lp && (strings.EqualFold(ah, lh) || isLoopback(ah) && isLoopback(lh))
}

func isLoopback(host string) bool {
	host = strings.Trim(host, "[]")
	if strings.EqualFold(host, "localhost") || host == "::1" {
		return true
	}

	ip := net.ParseIP(host)
	return ip != nil && ip.IsLoopback()
}

func handleBlocked(w dns.ResponseWriter, m *dns.Msg) {
	r := new(dns.Msg)
	r.SetRcode(m, dns.RcodeNameError)
	_ = w.WriteMsg(r)
}

func handleServerName(w dns.ResponseWriter, m *dns.Msg) {
	r := new(dns.Msg)
	r.SetReply(m)

	for i := 0; i < len(m.Question); i++ {
		rr, err := dns.NewRR(fmt.Sprintf("%s PTR Netrix", m.Question[i].Name))
		if err != nil {
			fmt.Printf("[aiodns][dns.NewRR] %v\n", err)
			return
		}

		r.Answer = append(m.Answer, rr)
	}

	_ = w.WriteMsg(r)
}

func handleChinaDNS(w dns.ResponseWriter, m *dns.Msg) {
	if blockedQuery(m) {
		recordQuery(questionName(m), true)
		handleBlocked(w, m)
		return
	}

	recordQuery(questionName(m), false)
	r, err := exchangeWithFallback(&CDNS, m, ChinaDNS)
	if err != nil {
		fmt.Printf("[aiodns] handleChinaDNS: %v\n", err)

		// Exchange returns no message on failure; writing nil would panic and take the whole process down
		r = new(dns.Msg)
		r.SetRcode(m, dns.RcodeServerFailure)
	}

	_ = w.WriteMsg(r)
}

func handleOtherDNS(w dns.ResponseWriter, m *dns.Msg) {
	if blockedQuery(m) {
		recordQuery(questionName(m), true)
		handleBlocked(w, m)
		return
	}

	recordQuery(questionName(m), false)
	r, err := exchangeWithFallback(&ODNS, m, OtherDNS)
	if err != nil {
		fmt.Printf("[aiodns] handleOtherDNS: %v\n", err)

		// Exchange returns no message on failure; writing nil would panic and take the whole process down
		r = new(dns.Msg)
		r.SetRcode(m, dns.RcodeServerFailure)
	}

	_ = w.WriteMsg(r)
}

func main() {

}

// ---- statistics ----
//
// Counters for the window: how many lookups the service answered, how many it refused, which names it
// refused and the most recent queries. Kept in memory; a snapshot is written to a file on request so no
// marshalling has to cross the C boundary.

type queryStat struct {
	Name    string `json:"name"`
	Blocked bool   `json:"blocked"`
	Time    string `json:"time"`
}

type domainStat struct {
	Name  string `json:"name"`
	Count uint64 `json:"count"`
}

type statsSnapshot struct {
	Started string       `json:"started"`
	Total   uint64       `json:"total"`
	Blocked uint64       `json:"blocked"`
	Domains []domainStat `json:"domains"`
	Recent  []queryStat  `json:"recent"`
}

const (
	statsRecentCap  = 300
	statsTopDomains = 100
)

var (
	statsMu      sync.Mutex
	statsStarted = time.Now()
	statsTotal   uint64
	statsBlocked uint64
	statsDomains = map[string]uint64{}
	statsRecent  = make([]queryStat, 0, statsRecentCap)
)

func questionName(m *dns.Msg) string {
	if len(m.Question) == 0 {
		return ""
	}

	return strings.TrimSuffix(strings.ToLower(m.Question[0].Name), ".")
}

func recordQuery(name string, blocked bool) {
	name = strings.TrimSuffix(strings.ToLower(strings.TrimSpace(name)), ".")
	if name == "" {
		return
	}

	statsMu.Lock()
	defer statsMu.Unlock()

	statsTotal++
	if blocked {
		statsBlocked++
		statsDomains[name]++
	}

	statsRecent = append(statsRecent, queryStat{Name: name, Blocked: blocked, Time: time.Now().Format(time.RFC3339)})
	if len(statsRecent) > statsRecentCap {
		statsRecent = statsRecent[len(statsRecent)-statsRecentCap:]
	}
}

func resetStats() {
	statsMu.Lock()
	defer statsMu.Unlock()

	statsStarted = time.Now()
	statsTotal = 0
	statsBlocked = 0
	statsDomains = map[string]uint64{}
	statsRecent = statsRecent[:0]
}

// dumpStats writes the counters as JSON. A path that cannot be written is logged, never fatal: statistics are
// a convenience and must not take DNS down.
func dumpStats(path string) {
	if path == "" {
		return
	}

	statsMu.Lock()
	snapshot := statsSnapshot{
		Started: statsStarted.Format(time.RFC3339),
		Total:   statsTotal,
		Blocked: statsBlocked,
	}

	domains := make([]domainStat, 0, len(statsDomains))
	for name, count := range statsDomains {
		domains = append(domains, domainStat{Name: name, Count: count})
	}

	recent := make([]queryStat, len(statsRecent))
	copy(recent, statsRecent)
	statsMu.Unlock()

	sort.Slice(domains, func(i, j int) bool {
		if domains[i].Count != domains[j].Count {
			return domains[i].Count > domains[j].Count
		}
		return domains[i].Name < domains[j].Name
	})

	if len(domains) > statsTopDomains {
		domains = domains[:statsTopDomains]
	}

	snapshot.Domains = domains
	snapshot.Recent = recent

	encoded, err := json.Marshal(snapshot)
	if err != nil {
		fmt.Printf("[aiodns][stats] marshal: %v\n", err)
		return
	}

	// write then rename: a reader (the window refreshes every two seconds) must never see a half written
	// snapshot, and a rename over the old file is atomic on every platform Go supports
	temp := path + ".tmp"
	if err := os.WriteFile(temp, encoded, 0o644); err != nil {
		fmt.Printf("[aiodns][stats] write: %v\n", err)
		return
	}

	if err := os.Rename(temp, path); err != nil {
		fmt.Printf("[aiodns][stats] rename: %v\n", err)
		_ = os.Remove(temp)
	}
}
