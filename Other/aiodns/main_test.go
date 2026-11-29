package main

import (
	"encoding/json"
	"net"
	"os"
	"path/filepath"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"github.com/miekg/dns"
)

type fakeWriter struct {
	dns.ResponseWriter
	written *dns.Msg
}

func (f *fakeWriter) WriteMsg(m *dns.Msg) error {
	// the real writer packs the message and panics on nil
	if _, err := m.Pack(); err != nil {
		return err
	}
	f.written = m
	return nil
}

func TestUpstreamFailureAnswersServFail(t *testing.T) {
	query := new(dns.Msg)
	query.SetQuestion("example.com.", dns.TypeA)

	for name, handle := range map[string]func(dns.ResponseWriter, *dns.Msg){
		"other": func(w dns.ResponseWriter, m *dns.Msg) {
			ODNS = dns.Client{Net: "tcp", Timeout: time.Second}
			OtherDNS = "127.0.0.1:1" // nothing listens here
			handleOtherDNS(w, m)
		},
		"china": func(w dns.ResponseWriter, m *dns.Msg) {
			CDNS = dns.Client{Net: "tcp", Timeout: time.Second}
			ChinaDNS = "127.0.0.1:1"
			handleChinaDNS(w, m)
		},
	} {
		w := &fakeWriter{}
		handle(w, query)

		if w.written == nil || w.written.Rcode != dns.RcodeServerFailure || w.written.Id != query.Id {
			t.Fatalf("%s: got %+v, want a SERVFAIL reply to the query", name, w.written)
		}
	}
}

func resetBlockList(t *testing.T) {
	t.Helper()
	Block = map[string]struct{}{}
	t.Cleanup(func() { Block = map[string]struct{}{} })
}

func TestBlockListMatchesParentAndSubdomains(t *testing.T) {
	resetBlockList(t)

	path := filepath.Join(t.TempDir(), "domains.txt")
	list := "# generated header\nads.example.com\n\n0.0.0.0 tracker.example.net\nplain.example.org\n"
	if err := os.WriteFile(path, []byte(list), 0o600); err != nil {
		t.Fatal(err)
	}

	loadBlockList(path)

	cases := map[string]bool{
		"ads.example.com.":         true,
		"x.ads.example.com.":       true,
		"tracker.example.net.":     true,
		"deep.tracker.example.net.": true,
		"plain.example.org.":       true,
		"example.com.":             false,
		"adss.example.com.":        false,
	}

	for name, want := range cases {
		if got := isBlocked(name); got != want {
			t.Fatalf("isBlocked(%q) = %t, want %t", name, got, want)
		}
	}
}

func TestBlockListMissingFileKeepsDnsWorking(t *testing.T) {
	resetBlockList(t)

	loadBlockList(filepath.Join(t.TempDir(), "missing.txt"))

	if len(Block) != 0 {
		t.Fatalf("Block has %d entries, want 0", len(Block))
	}
	if isBlocked("example.com.") {
		t.Fatal("nothing may be blocked without a list")
	}
}

func TestBlockedQueryAnswersNXDOMAIN(t *testing.T) {
	resetBlockList(t)
	Block = map[string]struct{}{"ads.example.com.": {}}

	query := new(dns.Msg)
	query.SetQuestion("x.ads.example.com.", dns.TypeAAAA)

	w := &fakeWriter{}
	handleOtherDNS(w, query)

	if w.written == nil || w.written.Rcode != dns.RcodeNameError || w.written.Id != query.Id {
		t.Fatalf("got %+v, want an NXDOMAIN reply to the query", w.written)
	}
}

// end to end: a real listener answers the blocked name, so the C entry point, the mux and the
// handler wiring are covered too
func TestServedBlockedNameIsNXDOMAIN(t *testing.T) {
	resetBlockList(t)

	path := filepath.Join(t.TempDir(), "domains.txt")
	if err := os.WriteFile(path, []byte("ads.example.com\n"), 0o600); err != nil {
		t.Fatal(err)
	}

	BlockPath = path
	Path = ""
	Listen = "127.0.0.1:15353"
	ChinaDNS = "127.0.0.1:1"
	OtherDNS = "127.0.0.1:1"
	CDNS = dns.Client{Net: "tcp", Timeout: time.Second}
	ODNS = dns.Client{Net: "tcp", Timeout: time.Second}
	t.Cleanup(func() { BlockPath = "" })

	if !aiodns_init() {
		t.Fatal("aiodns_init failed")
	}
	defer aiodns_free()

	client := dns.Client{Timeout: 2 * time.Second}
	query := new(dns.Msg)
	query.SetQuestion("sub.ads.example.com.", dns.TypeA)

	reply, _, err := client.Exchange(query, Listen)
	if err != nil {
		t.Fatalf("exchange: %v", err)
	}
	if reply.Rcode != dns.RcodeNameError {
		t.Fatalf("got %s, want NXDOMAIN", dns.RcodeToString[reply.Rcode])
	}
}

func TestFallbackAnswersWhenPrimaryFails(t *testing.T) {
	// a real listener stands in for the resolver of the physical adapter
	pc, err := net.ListenPacket("udp", "127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}

	srv := &dns.Server{PacketConn: pc, Handler: dns.HandlerFunc(func(w dns.ResponseWriter, m *dns.Msg) {
		r := new(dns.Msg)
		r.SetReply(m)
		rr, err := dns.NewRR(m.Question[0].Name + " 60 IN A 192.0.2.1")
		if err != nil {
			t.Errorf("NewRR: %v", err)
		}
		r.Answer = append(r.Answer, rr)
		_ = w.WriteMsg(r)
	})}
	go func() { _ = srv.ActivateAndServe() }()
	t.Cleanup(func() { _ = srv.Shutdown() })

	FBC = dns.Client{Net: "udp", Timeout: 2 * time.Second}
	FallbackDNS = []string{pc.LocalAddr().String()}
	t.Cleanup(func() { FallbackDNS = nil })

	query := new(dns.Msg)
	query.SetQuestion("example.com.", dns.TypeA)

	// the primary is a dead port, so the answer can only come from the fallback
	r, err := exchangeWithFallback(&dns.Client{Net: "tcp", Timeout: time.Second}, query, "127.0.0.1:1")
	if err != nil {
		t.Fatalf("exchangeWithFallback: %v", err)
	}
	if r == nil || r.Rcode != dns.RcodeSuccess || len(r.Answer) != 1 {
		t.Fatalf("got %+v, want one answer from the fallback", r)
	}
}

func TestFallbackNeverLoopsBackIntoThisProcess(t *testing.T) {
	Listen = "127.0.0.1:53"
	t.Cleanup(func() { Listen = "" })

	for _, addr := range []string{"127.0.0.1:53", "localhost:53", "[::1]:53"} {
		if !isThisListener(addr) {
			t.Fatalf("isThisListener(%q) = false, want true", addr)
		}
	}

	for _, addr := range []string{"192.168.1.1:53", "127.0.0.1:5353"} {
		if isThisListener(addr) {
			t.Fatalf("isThisListener(%q) = true, want false", addr)
		}
	}
}

func TestReloadPicksUpANewList(t *testing.T) {
	resetBlockList(t)

	path := filepath.Join(t.TempDir(), "domains.txt")
	if err := os.WriteFile(path, []byte("first.example.com\n"), 0o600); err != nil {
		t.Fatal(err)
	}

	loadBlockList(path)
	if !isBlocked("first.example.com.") {
		t.Fatal("the first list was not loaded")
	}

	if err := os.WriteFile(path, []byte("second.example.com\n"), 0o600); err != nil {
		t.Fatal(err)
	}

	loadBlockList(path)
	if isBlocked("first.example.com.") {
		t.Fatal("an entry of the replaced list is still blocked")
	}
	if !isBlocked("second.example.com.") {
		t.Fatal("the reloaded list was not applied")
	}
}

func TestReloadWithoutPathClearsTheList(t *testing.T) {
	resetBlockList(t)
	Block = map[string]struct{}{"ads.example.com.": {}}

	loadBlockList("")

	if isBlocked("ads.example.com.") {
		t.Fatal("nothing may be blocked once the list is gone")
	}
}

func TestStatsCountBlockedQueriesAndDump(t *testing.T) {
	resetStats()

	recordQuery("ads.example.com.", true)
	recordQuery("ads.example.com.", true)
	recordQuery("ok.example.com.", false)

	path := filepath.Join(t.TempDir(), "stats.json")
	dumpStats(path)

	data, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}

	var snapshot statsSnapshot
	if err := json.Unmarshal(data, &snapshot); err != nil {
		t.Fatal(err)
	}

	if snapshot.Total != 3 || snapshot.Blocked != 2 {
		t.Fatalf("total/blocked = %d/%d, want 3/2", snapshot.Total, snapshot.Blocked)
	}

	if len(snapshot.Domains) != 1 || snapshot.Domains[0].Name != "ads.example.com" || snapshot.Domains[0].Count != 2 {
		t.Fatalf("domains = %+v, want ads.example.com x2", snapshot.Domains)
	}

	if len(snapshot.Recent) != 3 {
		t.Fatalf("recent = %d entries, want 3", len(snapshot.Recent))
	}

	// the newest entry is last, and dot suffixes are trimmed for the window
	if snapshot.Recent[2].Name != "ok.example.com" || snapshot.Recent[2].Blocked {
		t.Fatalf("recent[2] = %+v", snapshot.Recent[2])
	}
}

func TestStatsIgnoresAnEmptyQuestion(t *testing.T) {
	resetStats()

	recordQuery(questionName(new(dns.Msg)), true)
	recordQuery("", true)
	recordQuery("   ", true)

	path := filepath.Join(t.TempDir(), "stats.json")
	dumpStats(path)
	data, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}

	var snapshot statsSnapshot
	if err := json.Unmarshal(data, &snapshot); err != nil {
		t.Fatal(err)
	}

	if snapshot.Total != 0 || len(snapshot.Domains) != 0 {
		t.Fatalf("got total %d, %d domains; want nothing recorded", snapshot.Total, len(snapshot.Domains))
	}
}

func TestStatsKeepsTheHundredMostFrequentDomains(t *testing.T) {
	resetStats()

	// 150 names, the later ones more frequent, so the sort has to do the work
	for i := 0; i < 150; i++ {
		for n := 0; n <= i; n++ {
			recordQuery(strings.ToLower(string(rune('a'+i%26))) + strconv.Itoa(i) + ".example.", true)
		}
	}

	path := filepath.Join(t.TempDir(), "stats.json")
	dumpStats(path)
	data, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}

	var snapshot statsSnapshot
	if err := json.Unmarshal(data, &snapshot); err != nil {
		t.Fatal(err)
	}

	if len(snapshot.Domains) != statsTopDomains {
		t.Fatalf("domains = %d, want the cap %d", len(snapshot.Domains), statsTopDomains)
	}

	for i := 1; i < len(snapshot.Domains); i++ {
		if snapshot.Domains[i-1].Count < snapshot.Domains[i].Count {
			t.Fatalf("not sorted at %d: %d before %d", i, snapshot.Domains[i-1].Count, snapshot.Domains[i].Count)
		}
	}

	// the most frequent name is the last one recorded (count 150)
	if snapshot.Domains[0].Count != 150 {
		t.Fatalf("top count = %d, want 150", snapshot.Domains[0].Count)
	}
}

func TestStatsRecentRingKeepsTheNewest(t *testing.T) {
	resetStats()

	for i := 0; i < statsRecentCap+25; i++ {
		recordQuery("q"+strconv.Itoa(i)+".example.", false)
	}

	path := filepath.Join(t.TempDir(), "stats.json")
	dumpStats(path)
	data, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}

	var snapshot statsSnapshot
	if err := json.Unmarshal(data, &snapshot); err != nil {
		t.Fatal(err)
	}

	if len(snapshot.Recent) != statsRecentCap {
		t.Fatalf("recent = %d, want %d", len(snapshot.Recent), statsRecentCap)
	}

	if snapshot.Recent[0].Name != "q25.example" {
		t.Fatalf("oldest kept = %q, want q25.example", snapshot.Recent[0].Name)
	}
}

func TestStatsResetClearsEverything(t *testing.T) {
	recordQuery("ads.example.com.", true)
	resetStats()

	path := filepath.Join(t.TempDir(), "stats.json")
	dumpStats(path)
	data, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}

	var snapshot statsSnapshot
	if err := json.Unmarshal(data, &snapshot); err != nil {
		t.Fatal(err)
	}

	if snapshot.Total != 0 || snapshot.Blocked != 0 || len(snapshot.Recent) != 0 || len(snapshot.Domains) != 0 {
		t.Fatalf("after reset: %+v", snapshot)
	}
}

func TestStatsDumpToAnUnwritablePathDoesNotPanic(t *testing.T) {
	resetStats()
	recordQuery("ads.example.com.", true)

	// no directory, no permission needed: this must only print, never take DNS down
	dumpStats(filepath.Join(t.TempDir(), "missing", "deeper", "stats.json"))
}

func TestStatsSurvivesConcurrentQueriesAndDumps(t *testing.T) {
	resetStats()

	var wg sync.WaitGroup
	for worker := 0; worker < 8; worker++ {
		wg.Add(1)
		go func(id int) {
			defer wg.Done()
			for i := 0; i < 200; i++ {
				recordQuery("d"+strconv.Itoa(i%17)+".example.", i%2 == 0)
			}
		}(worker)
	}

	path := filepath.Join(t.TempDir(), "stats.json")
	for i := 0; i < 20; i++ {
		dumpStats(path)
	}

	wg.Wait()
	dumpStats(path)

	data, err := os.ReadFile(path)
	if err != nil {
		t.Fatal(err)
	}

	var snapshot statsSnapshot
	if err := json.Unmarshal(data, &snapshot); err != nil {
		t.Fatal(err)
	}

	if snapshot.Total != 8*200 {
		t.Fatalf("total = %d, want %d", snapshot.Total, 8*200)
	}

	if snapshot.Blocked != 8*100 {
		t.Fatalf("blocked = %d, want %d", snapshot.Blocked, 8*100)
	}
}
