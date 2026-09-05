[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$projectRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$solutionPath = Join-Path $projectRoot 'SearchBarExtended.sln'
$artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts'))
$stagingRoot = Join-Path $artifactsRoot 'staging'
$releaseRoot = Join-Path $artifactsRoot 'release'
$pluginVersion = '1.5.0'
$matrix = @(
	@{ GameVersion = '3.11'; Configuration = '3.11-Release' },
	@{ GameVersion = '4.0'; Configuration = '4.0-Release' },
	@{ GameVersion = '4.1'; Configuration = '4.1-Release' }
)

function Assert-ArtifactsChild([string]$path) {
	$fullPath = [System.IO.Path]::GetFullPath($path)
	$prefix = $artifactsRoot.TrimEnd('\') + '\'
	if (-not $fullPath.StartsWith($prefix, [System.StringComparison]::OrdinalIgnoreCase)) {
		throw "Refusing to modify a path outside the artifacts directory: $fullPath"
	}
}

New-Item -ItemType Directory -Force -Path $stagingRoot, $releaseRoot | Out-Null

foreach ($target in $matrix) {
	& dotnet build $solutionPath -c $target.Configuration -p:DeployToGame=false
	if ($LASTEXITCODE -ne 0) {
		throw "Build failed for $($target.Configuration)."
	}

	$buildRoot = Join-Path $projectRoot "bin\$($target.GameVersion)\Release\SearchBarExtended"
	$pluginDll = Join-Path $buildRoot 'SearchBarExtended.dll'
	$pinyinDll = Join-Path $buildRoot 'hyjiacan.py4n.dll'
	if (-not (Test-Path -LiteralPath $pluginDll) -or -not (Test-Path -LiteralPath $pinyinDll)) {
		throw "Required runtime files are missing for SPT $($target.GameVersion)."
	}

	$targetStage = Join-Path $stagingRoot $target.GameVersion
	$pluginStage = Join-Path $targetStage 'BepInEx\plugins\SearchBarExtended'
	Assert-ArtifactsChild $targetStage
	if (Test-Path -LiteralPath $targetStage) {
		Remove-Item -LiteralPath $targetStage -Recurse -Force
	}
	New-Item -ItemType Directory -Force -Path $pluginStage | Out-Null
	Copy-Item -LiteralPath $pluginDll, $pinyinDll -Destination $pluginStage
	Copy-Item -LiteralPath (Join-Path $projectRoot 'THIRD_PARTY_NOTICES.md') -Destination $pluginStage

	$archivePath = Join-Path $releaseRoot "SearchBarExtended-$pluginVersion-SPT-$($target.GameVersion).zip"
	Assert-ArtifactsChild $archivePath
	if (Test-Path -LiteralPath $archivePath) {
		Remove-Item -LiteralPath $archivePath -Force
	}
	Compress-Archive -LiteralPath (Join-Path $targetStage 'BepInEx') -DestinationPath $archivePath -CompressionLevel Optimal
}

Get-ChildItem -LiteralPath $releaseRoot -Filter "SearchBarExtended-$pluginVersion-SPT-*.zip" |
	Sort-Object Name |
	Select-Object Name, Length, LastWriteTime
