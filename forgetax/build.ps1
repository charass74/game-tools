$ErrorActionPreference = 'Stop'
$projectDir = $PSScriptRoot
$outputDir = Join-Path $projectDir 'release'
New-Item -ItemType Directory -Force -Path $outputDir | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /codepage:65001 /target:winexe /platform:x64 /utf8output ('/out:' + (Join-Path $outputDir 'ForgeTax修改器.exe')) /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll (Join-Path $projectDir 'Trainer.cs') (Join-Path $projectDir 'Specs.cs') (Join-Path $projectDir 'Tests.cs')
if ($LASTEXITCODE -ne 0) { throw '编译失败' }
Copy-Item -LiteralPath (Join-Path $projectDir 'README.md') -Destination $outputDir -Force
