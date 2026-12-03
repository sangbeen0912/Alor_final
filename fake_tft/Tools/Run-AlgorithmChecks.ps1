param(
    [string]$UnityEditorDirectory = 'C:\Program Files\Unity\Hub\Editor\6000.3.23f1\Editor'
)
$ErrorActionPreference = 'Stop'
$projectDirectory = Split-Path -Parent $PSScriptRoot
$monoDirectory = Join-Path $UnityEditorDirectory 'Data\MonoBleedingEdge'
$monoExecutable = Join-Path $monoDirectory 'bin\mono.exe'
$compiler = Join-Path $monoDirectory 'lib\mono\4.5\mcs.exe'
if (!(Test-Path -LiteralPath $monoExecutable) -or !(Test-Path -LiteralPath $compiler)) {
    throw 'Unity Mono tools are missing. Pass -UnityEditorDirectory or run the Unity menu checks.'
}
$temporaryDirectory = Join-Path $env:TEMP ('TftChecks-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryDirectory | Out-Null
$testExecutable = Join-Path $temporaryDirectory 'AlgorithmChecks.exe'
$sources = @((Get-ChildItem -LiteralPath (Join-Path $projectDirectory 'Assets\Scripts\Core') -Filter '*.cs').FullName)
$sources += Join-Path $projectDirectory 'Assets\Scripts\Editor\AlgorithmChecks.cs'
$sources += Join-Path $projectDirectory 'Assets\Scripts\Editor\ItemTraitChecks.cs'
$sources += Join-Path $projectDirectory 'Assets\Scripts\Runtime\FieldLayout.cs'
$sources += Join-Path $projectDirectory 'Assets\Scripts\Runtime\PlacementDrag.cs'
$sources += Join-Path $projectDirectory 'Assets\Scripts\Runtime\ItemDrag.cs'
$sources += Join-Path $PSScriptRoot 'CheckRunner.cs'
try {
    & $monoExecutable $compiler -langversion:7.2 -r:System.Core "-out:$testExecutable" $sources
    if ($LASTEXITCODE -ne 0) { throw 'Algorithm check compilation failed.' }
    $documentationDirectory = Join-Path $projectDirectory 'Documentation'
    New-Item -ItemType Directory -Path $documentationDirectory -Force | Out-Null
    & $monoExecutable $testExecutable (Join-Path $documentationDirectory 'algorithm-test-results.txt')
    if ($LASTEXITCODE -ne 0) { throw 'Algorithm checks failed. Read Documentation/algorithm-test-results.txt.' }
}
finally {
    # Remove only the two exact temporary paths created by this script, without recursion.
    if (Test-Path -LiteralPath $testExecutable) { Remove-Item -LiteralPath $testExecutable }
    if ((Get-ChildItem -LiteralPath $temporaryDirectory -Force | Measure-Object).Count -eq 0) {
        Remove-Item -LiteralPath $temporaryDirectory
    }
}
