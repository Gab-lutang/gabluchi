# Ensure Parsec VDD display stays alive for Sunshine
$exe = "C:\Users\Administrator\projectscud\gabluchi\vdd-tools\vddswitcher\vddswitcherd.exe"
$running = Get-Process vddswitcherd -ErrorAction SilentlyContinue
if (-not $running) {
  Start-Process -FilePath $exe -ArgumentList '--width','1920','--height','1080','--fps','60','--async' -WindowStyle Hidden
}
