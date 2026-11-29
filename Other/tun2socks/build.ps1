Set-Location (Split-Path $MyInvocation.MyCommand.Path -Parent)

# ponytail: the original tun2socks.bin was built with go1.17.1, but the module now needs go >= 1.25.0
# (golang.org/x/sys v0.45.0 and golang.org/x/net v0.55.0); CI installs it and exports GO125 (its GOROOT)
$go = if ( $Env:GO125 ) { Join-Path $Env:GO125 'bin\go.exe' } else { 'go' }

$Env:CGO_ENABLED='1'
$Env:GOROOT_FINAL='/usr'

$Env:GOOS='windows'
$Env:GOARCH='amd64'
& $go build -a -buildmode=c-shared -trimpath -asmflags '-s -w' -ldflags '-s -w' -o '..\release\tun2socks.bin'
exit $lastExitCode
