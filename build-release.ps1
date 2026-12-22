[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$projectRoot = [System.IO.Path]::GetFullPath($PSScriptRoot)
$solutionPath = Join-Path $projectRoot 'SearchBarExtended.sln'
$il2cppProjectPath = Join-Path $projectRoot 'IL2CPP\SearchBarExtended.IL2CPP.csproj'
$artifactsRoot = [System.IO.Path]::GetFullPath((Join-Path $projectRoot 'artifacts'))
$pluginVersion = '1.7.0'
$stagingRoot = Join-Path $artifactsRoot "staging\$pluginVersion"
$releaseRoot = Join-Path $artifactsRoot 'release'
$matrix = @(
	@{ GameVersion = '3.11'; Configuration = '3.11-Release'; Project = $solutionPath; BuildRoot = 'bin\3.11\Release\SearchBarExtended' },
	@{ GameVersion = '4.0'; Configuration = '4.0-Release'; Project = $solutionPath; BuildRoot = 'bin\4.0\Release\SearchBarExtended' },
	@{ GameVersion = '4.1'; Configuration = '4.1-Release'; Project = $solutionPath; BuildRoot = 'bin\4.1\Release\SearchBarExtended' },
	@{ GameVersion = '5.0-IL2CPP'; Configuration = 'Release'; Project = $il2cppProjectPath; BuildRoot = 'bin\5.0-IL2CPP\Release\SearchBarExtended' }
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
	& dotnet build $target.Project -c $target.Configuration -p:DeployToGame=false
	if ($LASTEXITCODE -ne 0) {
		throw "Build failed for SPT $($target.GameVersion)."
	}

	$buildRoot = Join-Path $projectRoot $target.BuildRoot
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
