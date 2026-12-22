# 单文件桌面版的构建脚本，使用系统提供的 .NET Framework 编译器。
param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$work=Join-Path $PSScriptRoot '.build'
$packages=Join-Path $work 'packages'
New-Item -Force -ItemType Directory -Path $packages | Out-Null
function Get-BuildDependency([string]$name, [string]$version, [string]$sha256) {
    $archive=Join-Path $packages "$name.zip"
    $path=Join-Path $packages $name
    if (!(Test-Path -LiteralPath $archive) -or (Get-FileHash -LiteralPath $archive).Hash -ne $sha256) {
        & curl.exe -fsSL --retry 2 "https://api.nuget.org/v3-flatcontainer/$name/$version/$name.$version.nupkg" -o $archive
        if ($LASTEXITCODE -or (Get-FileHash -LiteralPath $archive).Hash -ne $sha256) { throw "Package verification failed: $name" }
    }
    if (!(Test-Path -LiteralPath "$path\lib")) {
        Expand-Archive -LiteralPath $archive -DestinationPath $path -Force
    }
    return $path
}
$edge=Get-BuildDependency 'microsoft.web.webview2' '1.0.3650.58' '911A472128C82AC8BAA0C486C23342CC9DD6E7DC50D754E676726642CA065C60'
$yaml=Get-BuildDependency 'yamldotnet' '16.3.0' 'E068BCC1243C46C8BFDFE2F27A026BFFF03CDE7C67D9F37C2CDD70BD24A9DFD4'
$libs=@("$edge\lib\net462\Microsoft.Web.WebView2.Core.dll","$edge\lib\net462\Microsoft.Web.WebView2.WinForms.dll","$yaml\lib\net47\YamlDotNet.dll")
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$options=@('/nologo','/codepage:65001','/optimize+','/platform:x64','/r:System.Web.Extensions.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.dll','/r:Microsoft.CSharp.dll','/r:System.Web.dll')
foreach($lib in $libs) { $options+="/r:$lib"; $options+="/res:$lib,$([System.IO.Path]::GetFileName($lib))" }
$options+="/res:$edge\runtimes\win-x64\native\WebView2Loader.dll,WebView2Loader.dll"
foreach($item in @('index.html','style.css','app.js','icons.json','summaries.json','THIRD-PARTY-NOTICES.txt')) { $options+="/res:src\$item,$item" }
$options += @('/win32icon:src\SkillShelf.ico','/win32manifest:src\app.manifest','src\Program.cs','src\Library.cs','src\Recycle.cs')
if ($Test) {
    & $compiler /target:exe /define:TEST /out:.build\Checks.exe @options tests\Checks.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    & .\.build\Checks.exe
    if ($LASTEXITCODE) { throw 'Checks failed' }
}
& $compiler /target:winexe /out:SkillShelf.exe @options
if ($LASTEXITCODE) { throw 'Build failed' }
Get-Item -LiteralPath '.\SkillShelf.exe' | Select-Object FullName,Length,LastWriteTime
