# Run only on a fresh hosted CI runner.
$ErrorActionPreference='Stop'
if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted'){throw 'Use a disposable hosted runner'}
$dir=Join-Path $env:RUNNER_TEMP "Prism-$([guid]::NewGuid())"
$setup=(Resolve-Path "$PSScriptRoot/../artifacts/*-Setup.exe").Path
$flags='/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /DIR="'+$dir+'"'
$p=Start-Process $setup -ArgumentList $flags -Wait -WindowStyle Hidden -PassThru
if($p.ExitCode){throw "Setup failed $($p.ExitCode)"}
foreach($file in 'TGPrism.exe','TGPrism.dll','tdjson.dll','QRCoder.dll','coreclr.dll'){
 if((Get-FileHash "$dir/$file").Hash -ne (Get-FileHash "$PSScriptRoot/../artifacts/portable/$file").Hash){throw "Incorrect payload $file"}
}
$p=Start-Process "$dir/unins000.exe" -ArgumentList '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -WindowStyle Hidden -Wait -PassThru
if($p.ExitCode -or (Test-Path "$dir/TGPrism.exe")){throw 'Removal failed'}
Write-Host 'Per-user install, payload verification and uninstall passed'
