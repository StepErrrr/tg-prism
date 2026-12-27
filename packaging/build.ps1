param([string]$Compiler,[switch]$IncludeRegistration)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$true
Set-Location "$PSScriptRoot/.."
dotnet restore --locked-mode
dotnet build -c Debug --no-restore -warnaserror
dotnet build -c Release --no-restore -warnaserror
dotnet run --no-build -c Release --project Tests
$dest="$PWD/artifacts/portable"
if(Test-Path $dest){throw 'Use a clean artifacts directory'}
$config="$PWD/App/obj/developer.json"
if($IncludeRegistration){
 if($env:TELEGRAM_API_ID -notmatch '^[1-9][0-9]{0,8}$' -or $env:TELEGRAM_API_HASH -notmatch '^[a-fA-F0-9]{32}$'){throw 'Invalid developer registration'}
 if(Test-Path $config){throw 'Use a clean App/obj folder'}
 @{Id=$env:TELEGRAM_API_ID;Hash=$env:TELEGRAM_API_HASH}|ConvertTo-Json -Compress|Set-Content $config -Encoding utf8NoBOM
}
try{
dotnet publish App -p:IncludeRegistration=$($IncludeRegistration.IsPresent) -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -p:RestoreLockedMode=true -o $dest
 }finally{if($IncludeRegistration){Remove-Item -LiteralPath $config}}
if(!(Test-Path "$dest/tdjson.dll")){throw 'Missing TDLib'}
Copy-Item LICENSE,THIRD-PARTY.md,README.md,README.ru.md -Destination $dest
Copy-Item docs/licenses $dest -Recurse
$nuget=if($env:NUGET_PACKAGES){$env:NUGET_PACKAGES}else{"$HOME/.nuget/packages"}
$runtime="$nuget/microsoft.netcore.app.runtime.win-x64/10.0.16"
Copy-Item "$runtime/LICENSE.TXT" "$dest/licenses/dotnet.txt"
Copy-Item "$runtime/THIRD-PARTY-NOTICES.TXT" "$dest/licenses/dotnet-third-party.txt"
if(!$Compiler){
 $zip="$PWD/artifacts/inno.nupkg"
 Invoke-WebRequest https://api.nuget.org/v3-flatcontainer/tools.innosetup/6.7.3/tools.innosetup.6.7.3.nupkg -OutFile $zip
 if((Get-FileHash $zip).Hash -ne 'F780898E402FF80612CC8D9FCB8C6E02932BD1CB4C900FFDAA31F9341CFB49F4'){throw 'Compiler checksum mismatch'}
 [IO.Compression.ZipFile]::ExtractToDirectory($zip,"$PWD/artifacts/inno")
 $Compiler="$PWD/artifacts/inno/tools/ISCC.exe"
}
& $Compiler /Qp packaging/Prism.iss
[IO.Compression.ZipFile]::CreateFromDirectory($dest,"$PWD/artifacts/TGPrism-0.2.0-x64-Portable.zip")
Get-ChildItem artifacts/TGPrism-*.exe,artifacts/TGPrism-*.zip | ForEach-Object {"$((Get-FileHash $_.FullName).Hash.ToLower())  $($_.Name)"} | Set-Content artifacts/SHA256SUMS.txt -Encoding ascii
