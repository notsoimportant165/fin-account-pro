$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$distDir = Join-Path $root 'dist'
$stageDir = Join-Path $distDir 'staging'
$payloadZip = Join-Path $distDir 'payload.zip'
$setupExe = Join-Path $distDir 'FinAccountPro_Setup_v4.0_x64.exe'
$completeZip = Join-Path $distDir 'FinAccountPro_v4.0_Complete_Win64.zip'
$bundleSrcZip = Join-Path $distDir 'complete_stage'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fxDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$nodeSrc = 'C:\Users\souvi\.gemini\antigravity\scratch\tools\node-v24.22.0-win-x64\node.exe'

if (-not (Test-Path $csc)) { throw "C# compiler not found at $csc" }
if (-not (Test-Path $nodeSrc)) { throw "Bundled node.exe not found at $nodeSrc" }

# Clean previous build outputs
if (Test-Path $distDir) { Remove-Item -Recurse -Force $distDir }
New-Item -ItemType Directory -Force -Path $stageDir, (Join-Path $stageDir 'runtime'), (Join-Path $stageDir 'web\public'), (Join-Path $stageDir 'src'), (Join-Path $stageDir 'tests'), (Join-Path $stageDir 'installer') | Out-Null

Write-Host "1. Rebuilding core FinAccountPro.exe and running C# unit tests..."
powershell -ExecutionPolicy Bypass -File (Join-Path $root 'build.ps1')

Write-Host "2. Running Web engine & integration tests..."
& $nodeSrc (Join-Path $root 'web\test_web.js')
if ($LASTEXITCODE -ne 0) { throw "Web tests failed" }

Write-Host "3. Staging clean application files..."
Copy-Item (Join-Path $root 'FinAccountPro.exe') $stageDir
Copy-Item (Join-Path $root 'app.ico') $stageDir
Copy-Item (Join-Path $root 'app.manifest') $stageDir
Copy-Item (Join-Path $root 'build.ps1') $stageDir
Copy-Item (Join-Path $root 'Start Web UI.bat') $stageDir
Copy-Item (Join-Path $root 'README.md') $stageDir
Copy-Item (Join-Path $root 'README.md') (Join-Path $stageDir 'README.txt')

Copy-Item $nodeSrc (Join-Path $stageDir 'runtime\node.exe')

Copy-Item (Join-Path $root 'web\*.js') (Join-Path $stageDir 'web')
Copy-Item (Join-Path $root 'web\public\*') (Join-Path $stageDir 'web\public')
Copy-Item (Join-Path $root 'src\*.cs') (Join-Path $stageDir 'src')
Copy-Item (Join-Path $root 'tests\*.cs') (Join-Path $stageDir 'tests')
Copy-Item (Join-Path $root 'installer\*.cs') (Join-Path $stageDir 'installer')

Write-Host "4. Compiling native Windows Uninstaller (Uninstall.exe)..."
$uninstArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/win32icon:`"$(Join-Path $root 'app.ico')`"",
    "/win32manifest:`"$(Join-Path $root 'app.manifest')`"",
    "/out:`"$(Join-Path $stageDir 'Uninstall.exe')`"",
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    "`"$(Join-Path $root 'installer\Uninstaller.cs')`""
)
& $csc @uninstArgs
if ($LASTEXITCODE -ne 0) { throw "Uninstaller compilation failed" }

Write-Host "5. Creating compressed embedded payload..."
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stageDir, $payloadZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "6. Compiling Setup Wizard Installer ($setupExe)..."
$setupArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/win32icon:`"$(Join-Path $root 'app.ico')`"",
    "/win32manifest:`"$(Join-Path $root 'app.manifest')`"",
    "/resource:`"$payloadZip`",FinAccountProSetup.payload.zip",
    "/out:`"$setupExe`"",
    '/r:System.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    "/r:`"$(Join-Path $fxDir 'System.IO.Compression.dll')`"",
    "/r:`"$(Join-Path $fxDir 'System.IO.Compression.FileSystem.dll')`"",
    "`"$(Join-Path $root 'installer\SetupWizard.cs')`""
)
& $csc @setupArgs
if ($LASTEXITCODE -ne 0) { throw "Setup Wizard compilation failed" }

Write-Host "7. Building complete distribution ZIP ($completeZip)..."
New-Item -ItemType Directory -Force -Path $bundleSrcZip | Out-Null
$portableDir = Join-Path $bundleSrcZip 'FinAccountPro_Portable'
Copy-Item -Recurse $stageDir $portableDir
Copy-Item $setupExe $bundleSrcZip
Copy-Item (Join-Path $root 'README.md') $bundleSrcZip
Copy-Item (Join-Path $root 'build_package.ps1') $portableDir
[System.IO.Compression.ZipFile]::CreateFromDirectory($bundleSrcZip, $completeZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "8. Running automated silent installer extraction check..."
$testInstall = Join-Path $env:TEMP ("FinAcctInstallTest_" + [System.Guid]::NewGuid().ToString("N"))
try {
    $p = Start-Process -FilePath $setupExe -ArgumentList @('/S', "/D=$testInstall") -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Silent installer exited with code $($p.ExitCode)" }
    foreach ($req in @('FinAccountPro.exe', 'Uninstall.exe', 'runtime\node.exe', 'web\server.js', 'web\public\index.html', 'README.md', 'README.txt')) {
        $full = Join-Path $testInstall $req
        if (-not (Test-Path $full)) { throw "Missing extracted file after install: $req" }
    }
    Write-Host "   Silent install verification PASSED ($testInstall)"
}
finally {
    if (Test-Path $testInstall) { Remove-Item -Recurse -Force $testInstall }
}

# Clean up intermediate folders in dist
Remove-Item -Recurse -Force $stageDir, $bundleSrcZip, $payloadZip

$setupSizeMB = [Math]::Round((Get-Item $setupExe).Length / 1MB, 2)
$zipSizeMB = [Math]::Round((Get-Item $completeZip).Length / 1MB, 2)
Write-Host "DONE! Outputs:"
Write-Host " - Setup Wizard EXE : $setupExe ($setupSizeMB MB)"
Write-Host " - Complete App ZIP : $completeZip ($zipSizeMB MB)"
