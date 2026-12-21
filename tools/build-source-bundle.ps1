[CmdletBinding()]
param(
    [string]$OutputDirectory,
    [string]$CacheRoot
)

# Collects the source archives that accompany a SILframe release: FFmpeg and
# x264 (GPL) and mpv (LGPL) at the exact commits of the bundled binaries.

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$scriptDirectory = [System.IO.Path]::GetFullPath($PSScriptRoot)
$repositoryRoot = [System.IO.Path]::GetFullPath((Split-Path -Parent $scriptDirectory))
if (-not $OutputDirectory) { $OutputDirectory = Join-Path $repositoryRoot 'artifacts\sources' }
if (-not $CacheRoot) { $CacheRoot = Join-Path $scriptDirectory '.cache\sources' }
$outputPath = [System.IO.Path]::GetFullPath($OutputDirectory)
$cachePath = [System.IO.Path]::GetFullPath($CacheRoot)
$requiredOutputPrefix = $repositoryRoot.TrimEnd('\') + '\'
if (-not $outputPath.StartsWith($requiredOutputPrefix, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "ソース一式の出力先はリポジトリ内に指定してください: $outputPath"
}

$archives = @(
    [pscustomobject]@{
        Name = 'ffmpeg-74e4393595-source.tar.gz'
        Url = 'https://github.com/FFmpeg/FFmpeg/archive/74e4393595cf2b5857f0da925c4e0dd74ea306e5.tar.gz'
        Sha256 = '4ae3618b0d38a14bb8f86a6b90de63c4b6b55d4de8e812a4900d07d2188b54de'
    },
    [pscustomobject]@{
        Name = 'x264-0480cb05-source.tar.gz'
        Url = 'https://code.videolan.org/videolan/x264/-/archive/0480cb05fa188d37ae87e8f4fd8f1aea3711f7ee/x264-0480cb05fa188d37ae87e8f4fd8f1aea3711f7ee.tar.gz'
        Sha256 = 'd0967a1348c85dfde363bb52610403be898171493100561efa0dd05d5fd1ae50'
    },
    [pscustomobject]@{
        Name = 'mpv-af4a2cd749-source.tar.gz'
        Url = 'https://github.com/mpv-player/mpv/archive/af4a2cd74959d5f734f3d772dae7362c661cf740.tar.gz'
        Sha256 = '9e587b1f900cfd8014c6cfe58daead7f254a5fde3b0df5f8575729bf2998958c'
    }
)

function Get-Sha256 {
    param([Parameter(Mandatory = $true)][string]$Path)
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Assert-NoReparsePath {
    param([Parameter(Mandatory = $true)][string]$Path)

    # The directory, everything in it, and every parent up to the drive root.
    $current = $Path
    while ($current) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "ジャンクションまたはシンボリックリンクは使えません: $current"
            }
        }
        $current = Split-Path -Parent $current
    }
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) { return }
    foreach ($child in Get-ChildItem -LiteralPath $Path -Force -Recurse) {
        if (($child.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "ジャンクションまたはシンボリックリンクは使えません: $($child.FullName)"
        }
    }
}

New-Item -ItemType Directory -Force -Path $cachePath | Out-Null
New-Item -ItemType Directory -Force -Path $outputPath | Out-Null
Assert-NoReparsePath -Path $cachePath
Assert-NoReparsePath -Path $outputPath

foreach ($archive in $archives) {
    $cached = Join-Path $cachePath $archive.Name
    if ((Test-Path -LiteralPath $cached -PathType Leaf) -and (Get-Sha256 $cached) -ne $archive.Sha256) {
        Remove-Item -LiteralPath $cached -Force
    }

    if (-not (Test-Path -LiteralPath $cached -PathType Leaf)) {
        Write-Host "ソースを取得します: $($archive.Name)"
        # A new, unpredictable name each time, so that nothing placed in the
        # cache beforehand can redirect the download.
        $partial = Join-Path $cachePath ([System.IO.Path]::GetRandomFileName() + '.partial')
        # code.videolan.org answers browser-like user agents with a bot check page.
        Invoke-WebRequest -Uri $archive.Url -OutFile $partial -UseBasicParsing -UserAgent 'SILframe-build-source-bundle'
        $actual = Get-Sha256 $partial
        if ($actual -ne $archive.Sha256) {
            Remove-Item -LiteralPath $partial -Force
            throw "SHA-256 が一致しません: $($archive.Name) (expected $($archive.Sha256), actual $actual)"
        }

        Move-Item -LiteralPath $partial -Destination $cached -Force
    }

    Copy-Item -LiteralPath $cached -Destination (Join-Path $outputPath $archive.Name) -Force
    Write-Host "確認しました: $($archive.Name)"
}

$buildReadme = Join-Path $repositoryRoot 'vendor\ffmpeg\README.txt'
if (-not (Test-Path -LiteralPath $buildReadme -PathType Leaf)) {
    throw "vendor\ffmpeg\README.txt がありません。先に tools\bootstrap-dependencies.ps1 を実行してください。"
}

Copy-Item -LiteralPath $buildReadme -Destination (Join-Path $outputPath 'FFmpeg-BUILD-README.txt') -Force
Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\SOURCES.md') -Destination (Join-Path $outputPath 'SOURCES.md') -Force

$sumLines = Get-ChildItem -LiteralPath $outputPath -File |
    Where-Object { $_.Name -ne 'SHA256SUMS.txt' } |
    Sort-Object Name |
    ForEach-Object { '{0}  {1}' -f (Get-Sha256 $_.FullName), $_.Name }
# LF line endings, so that 'sha256sum -c' also works outside Windows.
[System.IO.File]::WriteAllText((Join-Path $outputPath 'SHA256SUMS.txt'), (($sumLines -join "`n") + "`n"), (New-Object System.Text.UTF8Encoding($false)))

Write-Host "ソース一式を作成しました: $outputPath"
Get-ChildItem -LiteralPath $outputPath -File | Sort-Object Name | ForEach-Object {
    Write-Host ('  {0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB))
}
