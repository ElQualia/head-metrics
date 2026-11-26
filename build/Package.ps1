[CmdletBinding()]
param(
    [string[]] $GameVersion = @('1.29.1', '1.34.2', '1.37.1', '1.40.8')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'HeadMetrics.csproj'
$output = [IO.Directory]::CreateDirectory((Join-Path $root 'artifacts'))
Add-Type -AssemblyName System.IO.Compression.FileSystem

foreach ($target in $GameVersion) {
    & dotnet build $project -c Release "-p:GameVersion=$target" --nologo
    if ($LASTEXITCODE -ne 0) { throw "Beat Saber $target build failed." }
    $dll = Join-Path $root "bin/Release/$target/HeadMetrics.dll"
    $info = [Diagnostics.FileVersionInfo]::GetVersionInfo($dll)
    $version = "$($info.FileMajorPart).$($info.FileMinorPart).$($info.FileBuildPart)"
    $name = "HeadMetrics-v$version-bs$target.zip"
    $pending = Join-Path $output.FullName ([guid]::NewGuid().ToString() + '.tmp')
    try {
        $archive = [IO.Compression.ZipFile]::Open($pending, 'Create')
        try {
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $dll, 'Plugins/HeadMetrics.dll') | Out-Null
        } finally {
            $archive.Dispose()
        }
        Move-Item -LiteralPath $pending -Destination (Join-Path $output.FullName $name) -Force
        Write-Output "artifacts/$name"
    } finally {
        if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
    }
}
