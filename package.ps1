# Builds the Battlegrounds Tracker release artifacts:
#   - BattlegroundsTracker-v<version>-win-x64-setup.exe     (Inno Setup 6 installer)
#   - BattlegroundsTracker-v<version>-win-x64-portable.zip  (Portable archive)
#   - SHA256SUMS.txt                                        (SHA-256 checksums)

param(
	[ValidateSet("Debug", "Release")]
	[string]$Configuration = "Release",
	# Overrides the Version from BattlegroundsTracker.csproj (accepts "0.1.12" or "v0.1.12").
	[string]$Version,
	[switch]$SkipBuild,
	[switch]$SkipRestore
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$csprojPath = Join-Path $root "BattlegroundsTracker\BattlegroundsTracker.csproj"

# --- resolve version ---------------------------------------------------------------------------------
if ([string]::IsNullOrWhiteSpace($Version)) {
	[xml]$csproj = Get-Content -Path $csprojPath -Encoding UTF8
	$Version = ($csproj.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
	if ([string]::IsNullOrWhiteSpace($Version)) {
		throw "Could not determine <Version> from $csprojPath"
	}
}

$cleanVersion = $Version.Trim() -replace "^v", ""
$tag = "v$cleanVersion"
$baseNumeric = ($cleanVersion -split "-")[0]
$parts = @($baseNumeric -split "\.")
while ($parts.Count -lt 4) {
	$parts += "0"
}
$numericVersion = ($parts[0..3] -join ".")

Write-Host "Packaging Battlegrounds Tracker $tag (numeric: $numericVersion, config: $Configuration)..."

# --- build application -------------------------------------------------------------------------------
if (-not $SkipBuild) {
	$buildArgs = @{
		Configuration = $Configuration
		Version       = $cleanVersion
	}
	if ($SkipRestore) {
		$buildArgs["SkipRestore"] = $true
	}
	& (Join-Path $root "build.ps1") @buildArgs
	if ($LASTEXITCODE -ne 0) {
		exit $LASTEXITCODE
	}
}

$buildDir = Join-Path $root "BattlegroundsTracker\bin\x64\$Configuration"
$exePath = Join-Path $buildDir "BattlegroundsTracker.exe"
if (-not (Test-Path $exePath)) {
	throw "Built executable not found at $exePath. Run build.cmd -Configuration $Configuration first."
}

# --- locate Inno Setup 6 compiler (ISCC.exe) ---------------------------------------------------------
$isccCandidates = @()
if (-not [string]::IsNullOrWhiteSpace($env:ISCC_PATH)) {
	$isccCandidates += $env:ISCC_PATH
}
$isccCmd = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if (-not $isccCmd) {
	$isccCmd = Get-Command "iscc" -ErrorAction SilentlyContinue
}
if ($isccCmd) {
	$isccCandidates += $isccCmd.Source
}
$isccCandidates += @(
	(Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
	(Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
	(Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe")
)

$iscc = $isccCandidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $iscc) {
	throw "Inno Setup 6 compiler (ISCC.exe) not found. Install Inno Setup 6 (https://jrsoftware.org/isinfo.php) or set ISCC_PATH."
}
Write-Host "ISCC:    $iscc"

# --- stage clean runtime payload ---------------------------------------------------------------------
$outDir = Join-Path $root "release-artifacts"
$stagingRoot = Join-Path $outDir "_staging"
$portableFolderName = "BattlegroundsTracker-$tag-win-x64"
$stageAppDir = Join-Path $stagingRoot $portableFolderName

if (Test-Path $outDir) {
	Remove-Item -Path $outDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $stageAppDir | Out-Null

$excludedFilePatterns = @("*.pdb", "*.xml.bak", "config.xml", "Crash report*.txt")
$excludedTopDirs = @("Logs", "Crash Reports", "HDTTools")

Get-ChildItem -Path $buildDir -Force | ForEach-Object {
	$item = $_
	if ($item.PSIsContainer) {
		if ($excludedTopDirs -contains $item.Name) {
			return
		}
		Copy-Item -Path $item.FullName -Destination (Join-Path $stageAppDir $item.Name) -Recurse -Force
	} else {
		foreach ($pat in $excludedFilePatterns) {
			if ($item.Name -like $pat) {
				return
			}
		}
		Copy-Item -Path $item.FullName -Destination (Join-Path $stageAppDir $item.Name) -Force
	}
}

Get-ChildItem -Path $stageAppDir -Recurse -Include "*.pdb" -File -ErrorAction SilentlyContinue | Remove-Item -Force

$artifacts = @()

# --- 1. Build Windows Setup installer (.exe) ---------------------------------------------------------
$issPath = Join-Path $root "installer\BattlegroundsTracker.iss"
$setupBaseName = "BattlegroundsTracker-$tag-win-x64-setup"
$setupExePath = Join-Path $outDir "$setupBaseName.exe"

& $iscc `
	"/Qp" `
	"/DAppVersion=$cleanVersion" `
	"/DNumericVersion=$numericVersion" `
	"/DBuildDir=$stageAppDir" `
	"/DOutputDirPath=$outDir" `
	"/DOutputBaseName=$setupBaseName" `
	$issPath

if ($LASTEXITCODE -ne 0 -or -not (Test-Path $setupExePath)) {
	throw "Inno Setup compilation failed (exit code $LASTEXITCODE)."
}
$artifacts += $setupExePath

# --- 2. Build Portable ZIP ---------------------------------------------------------------------------
$licensesDir = Join-Path $root "licenses"
if (Test-Path $licensesDir) {
	Copy-Item -Path $licensesDir -Destination (Join-Path $stageAppDir "licenses") -Recurse -Force
}
$portableZipPath = Join-Path $outDir "BattlegroundsTracker-$tag-win-x64-portable.zip"
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory(
	$stageAppDir,
	$portableZipPath,
	[System.IO.Compression.CompressionLevel]::Optimal,
	$true
)
$artifacts += $portableZipPath

Remove-Item -Path $stagingRoot -Recurse -Force

# --- 3. Generate SHA256SUMS.txt ----------------------------------------------------------------------
$sha256 = [System.Security.Cryptography.SHA256]::Create()
try {
	$sumLines = foreach ($file in $artifacts) {
		$stream = [System.IO.File]::OpenRead($file)
		try {
			$hashBytes = $sha256.ComputeHash($stream)
		} finally {
			$stream.Dispose()
		}
		$hash = ([System.BitConverter]::ToString($hashBytes) -replace "-", "").ToLowerInvariant()
		$leaf = [System.IO.Path]::GetFileName($file)
		"$hash  $leaf"
	}
} finally {
	$sha256.Dispose()
}
$sumsPath = Join-Path $outDir "SHA256SUMS.txt"
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($sumsPath, $sumLines, $utf8NoBom)
$artifacts += $sumsPath

Write-Host ""
Write-Host "Packaged release artifacts for $tag in ${outDir}:" -ForegroundColor Green
foreach ($file in $artifacts) {
	$sizeMb = [Math]::Round((Get-Item $file).Length / 1MB, 2)
	Write-Host ("  - {0} ({1:N2} MB)" -f (Split-Path $file -Leaf), $sizeMb)
}
