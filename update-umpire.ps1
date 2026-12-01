# Updates the Umpire DLLs of the package from the release archive of vsa-template (umpire-<version>.zip).
# Unity cannot restore NuGet packages, so git keeps the DLLs. Run this script on a dev computer for each new release.
#
#   ./update-umpire.ps1 [-Version <version>] [-Archive <path of umpire-<version>.zip>]
#
# With no -Version and no -Archive, the script takes the newest template release (a preview release too).
# The script needs no token and no .NET SDK: the template repository is public.
# The script writes the Umpire version to the first line of the package README, and prints "version=<version>" as its
# last line. The package has its own version in package.json: the script does not change it.
param(
    [string]$Version,
    [string]$Archive
)
$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$repository = "MgCohen/vsa-template"
$package = Join-Path $PSScriptRoot "Packages/com.umpire.unity"
$runtime = Join-Path $package "Runtime"
$plugins = Join-Path $runtime "Plugins"

# Unity 6 ships these DLLs (Editor/Data/BCLExtensions/runtime/netstandard2.1). A second copy is a compile error.
$unityDlls = @(
    "Microsoft.Bcl.AsyncInterfaces.dll", "Microsoft.Extensions.DependencyInjection.Abstractions.dll",
    "Microsoft.Extensions.Logging.Abstractions.dll", "System.Collections.Immutable.dll", "System.Diagnostics.DiagnosticSource.dll",
    "System.IO.Hashing.dll", "System.Reflection.Metadata.dll", "System.Runtime.CompilerServices.Unsafe.dll",
    "System.Text.Encodings.Web.dll", "System.Text.Json.dll"
)

# The .meta file of a new analyzer DLL. No platform: Unity does not reference the DLL and does not put it in a player.
$AnalyzerMeta = (@"
fileFormatVersion: 2
guid: {guid}
labels:
- RoslynAnalyzer
PluginImporter:
  externalObjects: {}
  serializedVersion: 2
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      Any:
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  userData:
  assetBundleName:
  assetBundleVariant:

"@).Replace("`r`n", "`n")

# The .meta file of a new definition DLL in Editor/Plugins: the Editor only, and only for an asmdef that names it.
$EditorPluginMeta = $AnalyzerMeta.Replace("labels:`n- RoslynAnalyzer`n", "").
    Replace("isExplicitlyReferenced: 0", "isExplicitlyReferenced: 1").
    Replace("      Editor: Editor`n    second:`n      enabled: 0", "      Editor: Editor`n    second:`n      enabled: 1")

$work = Join-Path ([IO.Path]::GetTempPath()) ("umpire-update-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $work | Out-Null
try {
    if (-not $Archive) {
        if (-not $Version) {
            # The first item of the release list is the newest release. "releases/latest" skips preview releases.
            $headers = @{ "User-Agent" = "umpire-update" }
            if ($env:GITHUB_TOKEN) { $headers["Authorization"] = "Bearer $env:GITHUB_TOKEN" }
            $releases = Invoke-RestMethod -Headers $headers -Uri "https://api.github.com/repos/$repository/releases?per_page=1"
            $Version = $releases[0].tag_name.TrimStart("v")
        }
        $Archive = Join-Path $work "umpire-$Version.zip"
        Invoke-WebRequest -UseBasicParsing -Uri "https://github.com/$repository/releases/download/v$Version/umpire-$Version.zip" -OutFile $Archive
    }

    $files = Join-Path $work "archive"
    Expand-Archive -Path $Archive -DestinationPath $files
    $manifest = Get-Content -Raw (Join-Path $files "manifest.json") | ConvertFrom-Json
    if ($Version -and $manifest.version -ne $Version) {
        throw "The archive is version $($manifest.version), not $Version."
    }
    $Version = $manifest.version

    # Each file of the manifest must have its SHA-256 value. A changed or missing file stops the update.
    foreach ($entry in $manifest.files) {
        $path = Join-Path $files $entry.path
        if (-not (Test-Path $path)) { throw "The archive has no $($entry.path)." }
        $hash = (Get-FileHash -Algorithm SHA256 $path).Hash.ToLowerInvariant()
        if ($entry.sha256 -and $hash -ne $entry.sha256) { throw "The SHA-256 value of $($entry.path) is not correct." }
    }

    # The runtime DLLs go to Runtime/Plugins. A DLL that is not in the archive goes, with its .meta file.
    # A DLL that stays keeps its .meta file, so its GUID stays the same.
    $dlls = @(Get-ChildItem (Join-Path $files "runtime/netstandard2.0") -Filter *.dll | Where-Object { $unityDlls -notcontains $_.Name })
    New-Item -ItemType Directory -Force $plugins | Out-Null
    foreach ($old in Get-ChildItem $plugins -Filter *.dll) {
        if (($dlls | ForEach-Object Name) -notcontains $old.Name) {
            Remove-Item $old.FullName, ($old.FullName + ".meta") -ErrorAction SilentlyContinue
        }
    }
    foreach ($dll in $dlls) {
        $target = Join-Path $plugins $dll.Name
        # Write the bytes, not Copy-Item, so that git sees no change of the file mode.
        [IO.File]::WriteAllBytes($target, [IO.File]::ReadAllBytes($dll.FullName))
        if (-not (Test-Path ($target + ".meta"))) {
            # A package from a git URL is immutable, so Unity cannot write a .meta file. The package must have it.
            $meta = "fileFormatVersion: 2`nguid: " + [guid]::NewGuid().ToString("N") + "`n"
            [IO.File]::WriteAllText($target + ".meta", $meta)
        }
    }

    # The analyzer entry of the engine and each DLL that it loads go to Analyzers at the package root, outside each
    # asmdef folder. So Unity runs them on each assembly, also on an app assembly that does not reference Umpire.Unity.
    # The analyzer saves a snapshot only for an Umpire compilation outside the ignored folders (Library/, Packages/).
    # Roslyn loads a dependency of an analyzer only if that file is also an analyzer item, so each DLL of the folder
    # gets the label RoslynAnalyzer. The label makes Unity use the DLL as an analyzer, not as a library.
    $analyzerFolder = Join-Path $package "Analyzers"
    # The analyzers of preview.29 and earlier were in Runtime/Analyzers. Move them, so each .meta file keeps its GUID.
    $oldAnalyzers = Join-Path $runtime "Analyzers"
    if ((Test-Path $oldAnalyzers) -and -not (Test-Path $analyzerFolder)) {
        Move-Item $oldAnalyzers $analyzerFolder
        if (Test-Path ($oldAnalyzers + ".meta")) { Move-Item ($oldAnalyzers + ".meta") ($analyzerFolder + ".meta") }
    }
    New-Item -ItemType Directory -Force $analyzerFolder | Out-Null
    # The analyzers of preview.24 and earlier were in the Runtime folder itself.
    foreach ($old in Get-ChildItem $runtime -Filter *.Analyzers.dll) {
        Remove-Item $old.FullName, ($old.FullName + ".meta") -ErrorAction SilentlyContinue
    }
    $analyzers = @(Get-ChildItem (Join-Path $files "analyzers/dotnet/cs") -Filter *.dll)
    foreach ($old in Get-ChildItem $analyzerFolder -Filter *.dll) {
        if (($analyzers | ForEach-Object Name) -notcontains $old.Name) {
            Remove-Item $old.FullName, ($old.FullName + ".meta") -ErrorAction SilentlyContinue
        }
    }
    foreach ($dll in $analyzers) {
        $target = Join-Path $analyzerFolder $dll.Name
        [IO.File]::WriteAllBytes($target, [IO.File]::ReadAllBytes($dll.FullName))
        if (-not (Test-Path ($target + ".meta"))) {
            [IO.File]::WriteAllText($target + ".meta", $AnalyzerMeta.Replace("{guid}", [guid]::NewGuid().ToString("N")))
        }
    }

    # The definition DLLs also go to Editor/Plugins, for the Editor only. A Definition/ asmdef compiles against them,
    # and the player gets no check-time code. They are explicitly referenced, so only a Definition/ asmdef uses them.
    $editorPlugins = Join-Path $package "Editor/Plugins"
    New-Item -ItemType Directory -Force $editorPlugins | Out-Null
    foreach ($name in "Umpire.Definition.dll", "Umpire.Vsa.Definition.dll") {
        $source = Join-Path $files "definition/netstandard2.0/$name"
        if (-not (Test-Path $source)) { throw "The archive has no definition/netstandard2.0/$name." }
        $target = Join-Path $editorPlugins $name
        [IO.File]::WriteAllBytes($target, [IO.File]::ReadAllBytes($source))
        if (-not (Test-Path ($target + ".meta"))) {
            [IO.File]::WriteAllText($target + ".meta", $EditorPluginMeta.Replace("{guid}", [guid]::NewGuid().ToString("N")))
        }
    }

    # The engine console goes to Editor/Engine~. Unity does not import a folder that ends with ~, so it does not load
    # these DLLs. After each compile, the Editor runs the engine with its own .NET runtime (Editor/Checks/UmpireBuild.cs).
    $engineSource = Join-Path $files "engine/net8.0"
    if (-not (Test-Path (Join-Path $engineSource "umpire-engine.dll"))) { throw "The archive has no engine/net8.0/umpire-engine.dll." }
    $engineFolder = Join-Path $package "Editor/Engine~"
    Remove-Item -Recurse -Force $engineFolder -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $engineFolder | Out-Null
    foreach ($file in Get-ChildItem $engineSource -File -Recurse) {
        $target = Join-Path $engineFolder $file.FullName.Substring($engineSource.Length + 1)
        New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
        [IO.File]::WriteAllBytes($target, [IO.File]::ReadAllBytes($file.FullName))
    }

    $readme = Join-Path $package "README.md"
    $text = [IO.File]::ReadAllText($readme) -replace 'The Umpire framework \([^)]*\)', ('The Umpire framework (' + $Version + ')')
    [IO.File]::WriteAllText($readme, $text)

    "Packages/com.umpire.unity: $($dlls.Count) runtime DLLs and $($analyzers.Count) analyzers of Umpire $Version (commit $($manifest.commit))."
    "version=$Version"
}
finally {
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
