$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    throw "64-bit .NET Framework C# compiler not found at $csc"
}

# 1. Generate app.ico (32x32 32-bit ARGB BMP-in-ICO) if not present
$icoPath = Join-Path $root "app.ico"
python -c @"
import struct
w, h = 32, 32
pixels = bytearray()
for y in range(h - 1, -1, -1):
    for x in range(w):
        # Rounded square background (#2563EB -> #0F172A gradient)
        dx = max(0, 3 - x, x - 28)
        dy = max(0, 3 - y, y - 28)
        if dx * dx + dy * dy > 9:
            pixels.extend((0, 0, 0, 0))
            continue
        r = int(15 + (37 - 15) * (1 - y / 31.0))
        g = int(23 + (99 - 23) * (1 - y / 31.0))
        b = int(42 + (235 - 42) * (1 - y / 31.0))
        # Draw crisp rising ledger bars in white/emerald
        is_bar1 = (7 <= x <= 10) and (17 <= y <= 24)
        is_bar2 = (14 <= x <= 17) and (12 <= y <= 24)
        is_bar3 = (21 <= x <= 24) and (7 <= y <= 24)
        if is_bar3:
            pixels.extend((129, 185, 16, 255)) # emerald BGRA
        elif is_bar1 or is_bar2:
            pixels.extend((255, 255, 255, 255))
        else:
            pixels.extend((b, g, r, 255))

and_mask = bytes([0] * (w * h // 8))
bih = struct.pack('<IIIHHIIIIII', 40, w, h * 2, 1, 32, 0, len(pixels) + len(and_mask), 0, 0, 0, 0)
img_data = bih + bytes(pixels) + and_mask
header = struct.pack('<HHH', 0, 1, 1)
entry = struct.pack('<BBBBHHII', w, h, 0, 0, 1, 32, len(img_data), 6 + 16)
with open(r'$icoPath', 'wb') as f:
    f.write(header + entry + img_data)
print('Generated app.ico')
"@

# 2. Compile and run Unit Tests
$testExe = Join-Path $root "tests\TestRunner.exe"
& $csc -nologo -target:exe -platform:x64 -out:$testExe `
    -r:System.dll -r:System.Web.Extensions.dll `
    src\Models.cs src\AccountingEngine.cs src\DataStorage.cs tests\TestRunner.cs
if ($LASTEXITCODE -ne 0) { throw "Test compilation failed" }

Write-Host "Running unit tests..."
& $testExe
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed" }

# 3. Compile plain Windows x64 GUI Executable
$outExe = Join-Path $root "FinAccountPro.exe"
& $csc -nologo -target:winexe -platform:x64 -optimize+ `
    -win32manifest:app.manifest -win32icon:app.ico `
    -out:$outExe `
    -r:System.dll -r:System.Drawing.dll -r:System.Windows.Forms.dll -r:System.Web.Extensions.dll `
    src\Models.cs src\AccountingEngine.cs src\DataStorage.cs src\Theme.cs src\Charts.cs src\Dialogs.cs src\MainForm.cs src\Program.cs
if ($LASTEXITCODE -ne 0) { throw "Main application compilation failed" }

$info = Get-Item $outExe
Write-Host ("Built successfully: {0} ({1:N0} bytes)" -f $info.FullName, $info.Length)
