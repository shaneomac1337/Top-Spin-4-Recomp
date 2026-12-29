# On Linux this sets up a build of the Windows port (cmake/windows-cross.cmake) and skips the
# tools that only run on Windows. It copies the Windows SDK and MSVC files, which Microsoft does
# not offer for Linux, from a Windows system drive mounted at -WindowsDrive (read-only is enough).
param([string]$SevenZipPath, [string]$WindowsDrive)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/Invoke-Hidden.ps1"
$projectRoot = Split-Path $PSScriptRoot -Parent
Set-Location $projectRoot
New-Item -ItemType Directory -Force .tools | Out-Null
$git = (Get-Command git).Source

# The pre-commit guard against game data and generated code (ADR-0006, .githooks/pre-commit).
$null = Invoke-Hidden $git @('config', 'core.hooksPath', '.githooks')
Write-Output 'Installed the pre-commit guard'

# Toolchains shared with the sister recomps. A junction to an existing copy saves
# ~2 GB; without one, the pinned artifact below is downloaded instead.
$shared = @(
    @{ Name = 'rexglue-0.10.0'; From = 'D:/Projects/SVR2011-RECOMP/.tools/rexglue-0.10.0' },
    @{ Name = 'llvm-21.1.8'; From = 'D:/Projects/SVR2011-RECOMP/.tools/llvm-21.1.8' },
    @{ Name = 'tracy-0.13.1'; From = 'D:/Projects/SVR2011-RECOMP/.tools/tracy-0.13.1' },
    @{ Name = 'fidelityfx-sdk'; From = 'D:/Projects/SVR2011-RECOMP/.tools/fidelityfx-sdk' },
    @{ Name = 'presentmon'; From = 'D:/Projects/WWE_ALLSTARS-RECOMP/.tools/presentmon' },
    @{ Name = 'dotnet-sdk'; From = 'D:/Projects/WWE_ALLSTARS-RECOMP/.tools/dotnet-sdk' }
)
foreach ($link in $shared) {
    $path = Join-Path '.tools' $link.Name
    if (!(Test-Path -LiteralPath $path) -and (Test-Path -LiteralPath $link.From)) {
        New-Item -ItemType Junction -Path $path -Target $link.From | Out-Null
        Write-Output "Linked $($link.Name) -> $($link.From)"
    }
}

$artifacts = @(
    @{
        File = 'rexglue-sdk-0.10.0-win-amd64.zip'
        Url = 'https://github.com/rexglue/rexglue-sdk/releases/download/v0.10.0/rexglue-sdk-0.10.0-win-amd64.zip'
        Sha256 = 'ad4485da853fbe932e9f5dbb643f9b5fe85dc73775ebbad4df6879fe6df0c11b'
        Destination = '.tools/rexglue-0.10.0'
        Executable = '.tools/rexglue-0.10.0/win-amd64/bin/rexglue.exe'
    },
    @{
        File = 'LLVM-21.1.8-win64.exe'
        Url = 'https://github.com/llvm/llvm-project/releases/download/llvmorg-21.1.8/LLVM-21.1.8-win64.exe'
        Sha256 = '7a5386c26497db1691f320121e5b113364dd0274b98e55f15f4dbc00c0450113'
        Destination = '.tools/llvm-21.1.8'
        Executable = '.tools/llvm-21.1.8/bin/clang++.exe'
    },
    @{
        # The launcher's SDK, pinned by launcher/global.json. Microsoft publishes SHA-512 only
        # (https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json).
        File = 'dotnet-sdk-10.0.405-win-x64.zip'
        Url = 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-win-x64.zip'
        Sha512 = '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
        Destination = '.tools/dotnet-sdk'
        # The version's own folder: a new pin installs beside the SDK already there.
        Executable = '.tools/dotnet-sdk/sdk/10.0.405/dotnet.dll'
    },
    @{
        # Reference emulator and oracle (docs/research/feasibility.md). Edge cuts several
        # releases a day; bump the tag and hash together. portable.txt keeps its config here.
        File = 'xenia-edge-4d07204.zip'
        Url = 'https://github.com/has207/xenia-edge/releases/download/4d07204/xenia_edge_windows.zip'
        Sha256 = '0df8d0742b12a64ed60de1d26d7f15edfd847ade4979af98be38a87ff5d9591e'
        Destination = '.tools/xenia-edge'
        Executable = '.tools/xenia-edge/xenia_edge.exe'
    },
    @{
        File = 'extract-xiso-202609111233.zip'
        Url = 'https://github.com/XboxDev/extract-xiso/releases/download/build-202609111233/extract-xiso-Win64_Release.zip'
        Sha256 = 'fc891dfa72f08e3838a2f8b7ec34a8e4d61678da1cc8fee879677f00bf114ce3'
        Destination = '.tools/extract-xiso'
        Executable = '.tools/extract-xiso/artifacts/extract-xiso.exe'
    },
    @{
        # The 'latest' tag is rolling: a new upload changes the hash and fails the check.
        File = 'xextool-20261002.zip'
        Url = 'https://github.com/Team-Resurgent/XexTool/releases/download/latest/XexTool-windows-x64.zip'
        Sha256 = 'e0c8cb74e98e3b87f147786688d9ab13dd755d1fcf5badc621bc66a4e89501e5'
        Destination = '.tools/xextool'
        Executable = '.tools/xextool/XexTool-windows-x64/XexTool.exe'
    },
    @{
        # The Python the pinned LLVM's lldb is built against (it imports python310.dll), for
        # scripts/lldb.cmd. 3.10.11 is the last 3.10 release with Windows binaries; the hash is
        # of the copy whose DLLs carry the Python Software Foundation's Authenticode signature.
        File = 'python-3.10.11-embed-amd64.zip'
        Url = 'https://www.python.org/ftp/python/3.10.11/python-3.10.11-embed-amd64.zip'
        Sha256 = '608619F8619075629C9C69F361352A0DA6ED7E62F83A0E19C63E0EA32EB7629D'
        Destination = '.tools/python-3.10.11-embed'
        Executable = '.tools/python-3.10.11-embed/python310.dll'
    },
    @{
        # The Lua 5.0 decompiler scripts/game_lua.ps1 uses (needs Java on PATH).
        File = 'unluac_2025_12_23.jar'
        Url = 'https://downloads.sourceforge.net/project/unluac/Unstable/unluac_2025_12_23.jar'
        Sha256 = '98BE0FA84AC73CA66DCE2842A2E4512226F4C611B6500DC96415571FC5538FCC'
        Destination = '.tools/unluac'
        Executable = '.tools/unluac/unluac.jar'
    }
)
if ($IsLinux) {
    $artifacts = @(
        @{
            File = 'rexglue-sdk-0.10.0-linux-amd64.zip'
            Url = 'https://github.com/rexglue/rexglue-sdk/releases/download/v0.10.0/rexglue-sdk-0.10.0-linux-amd64.zip'
            Sha256 = '0388edb3f8fb1444f1b0ad5d440cb02d9690ac20a76b04fd6b7dcc19f59328a6'
            Destination = '.tools/rexglue-0.10.0'
            Executable = '.tools/rexglue-0.10.0/linux-amd64/bin/rexglue'
        },
        @{
            File = 'LLVM-21.1.8-Linux-X64.tar.xz'
            Url = 'https://github.com/llvm/llvm-project/releases/download/llvmorg-21.1.8/LLVM-21.1.8-Linux-X64.tar.xz'
            Sha256 = 'b3b7f2801d15d50736acea3c73982994d025b01c2f035b91ae3b49d1b575732b'
            Destination = '.tools/llvm-21.1.8-linux'
            Executable = '.tools/llvm-21.1.8-linux/bin/clang++'
            # The whole archive unpacks to many times this.
            Members = @('clang', 'clang++', 'clang-21', 'clang-cl', 'clang-scan-deps', 'lld', 'lld-link', 'llvm-ar', 'llvm-lib',
                'llvm-mt', 'llvm-nm', 'llvm-objdump', 'llvm-pdbutil', 'llvm-ranlib', 'llvm-rc', 'llvm-readobj',
                'llvm-symbolizer' | ForEach-Object { "LLVM-21.1.8-Linux-X64/bin/$_" }) + 'LLVM-21.1.8-Linux-X64/lib/clang'
            Strip = 1
        },
        @{
            File = 'dotnet-sdk-10.0.405-linux-x64.tar.gz'
            Url = 'https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.405/dotnet-sdk-10.0.405-linux-x64.tar.gz'
            Sha512 = '04194d97c08e371b9a91fa0617ad23dc6b228d3f7c776201c01af1433d569f95f3f30c88c6617c3bbc70f54eb8b4c4333a8b02bdb3ec80fb684dce54e2a37da5'
            Destination = '.tools/dotnet-sdk'
            Executable = '.tools/dotnet-sdk/sdk/10.0.405/dotnet.dll'
        }
    )
}
foreach ($artifact in $artifacts) {
    if (Test-Path -LiteralPath $artifact.Executable) {
        Write-Output "Present $($artifact.Executable)"
        continue
    }
    $archive = Join-Path '.tools' $artifact.File
    if (!(Test-Path -LiteralPath $archive)) {
        Invoke-WebRequest $artifact.Url -OutFile $archive
    }
    $algorithm = if ($artifact.Sha512) { 'SHA512' } else { 'SHA256' }
    $expected = if ($artifact.Sha512) { $artifact.Sha512 } else { $artifact.Sha256 }
    if ((Get-FileHash $archive -Algorithm $algorithm).Hash -ne $expected) {
        throw "Checksum mismatch: $archive. No files were extracted."
    }
    if ($archive.EndsWith('.zip')) {
        Expand-Archive $archive $artifact.Destination -Force
    } elseif ($archive -match '\.tar\.[gx]z$') {
        # Unpacked beside the destination, over links to what is there already, and moved in when
        # complete, so a stopped run does not leave half a tool that looks present.
        $partial = "$($artifact.Destination).partial"
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial -Recurse -Force }
        New-Item -ItemType Directory $partial | Out-Null
        if (Test-Path -LiteralPath $artifact.Destination) {
            $null = Invoke-Hidden (Get-Command cp).Source @('-al', "$($artifact.Destination)/.", "$partial/")
        }
        $null = Invoke-Hidden (Get-Command tar).Source (@('-xf', $archive, '-C', $partial,
            "--strip-components=$([int]$artifact.Strip)") + @($artifact.Members | Where-Object { $_ }))
        if (Test-Path -LiteralPath $artifact.Destination) { Remove-Item -LiteralPath $artifact.Destination -Recurse -Force }
        Move-Item -LiteralPath $partial $artifact.Destination
    } elseif ($archive.EndsWith('.jar')) {
        New-Item -ItemType Directory -Force $artifact.Destination | Out-Null
        Copy-Item $archive $artifact.Executable
    } else {
        if (!$SevenZipPath) {
            $SevenZipPath = @((Get-Command 7z -ErrorAction SilentlyContinue).Source,
                "$env:ProgramFiles/7-Zip/7z.exe", 'D:/Tools/7-Zip/7z.exe') |
                Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
        }
        if (!$SevenZipPath -or !(Test-Path -LiteralPath $SevenZipPath)) {
            throw '7-Zip not found. Install it from https://www.7-zip.org or pass -SevenZipPath with the path to 7z.exe.'
        }
        Invoke-Hidden $SevenZipPath @('x', $archive, "-o$($artifact.Destination)", '-y')
    }
    Write-Output "Verified $($artifact.File)"
}
if ($IsLinux) {
    # Expand-Archive drops the executable bit.
    $null = Invoke-Hidden (Get-Command chmod).Source @('+x', '.tools/rexglue-0.10.0/linux-amd64/bin/rexglue')
    if ((& (Get-Command ldd).Source '.tools/llvm-21.1.8-linux/bin/lld' | Out-String) -match '(\S+) => not found') {
        throw "The pinned LLVM's linker needs $($Matches[1]). Install it, or copy it into .tools/llvm-21.1.8-linux/lib (Arch: package libxml2-legacy)."
    }
    if (Test-Path -LiteralPath '.tools/windows-sdk/msvc/include/vector') {
        Write-Output 'Present .tools/windows-sdk'
    } else {
        if (!$WindowsDrive) {
            throw 'The build needs the Windows SDK and MSVC files. Mount a Windows drive that has Visual Studio 2026 Build Tools and pass it as -WindowsDrive.'
        }
        . "$PSScriptRoot/Copy-WindowsSdk.ps1"
        Copy-WindowsSdk $WindowsDrive "$projectRoot/.tools/windows-sdk" 21
    }
} else {
    New-Item -ItemType File -Force .tools/xenia-edge/portable.txt | Out-Null
}

# Sources, unpatched. rexglue-source and xenosrecomp sit at the commits
# WWE_ALLSTARS-RECOMP builds on, so its patches/ port across cleanly.
$sources = @(
    @{ Name = 'rexglue-source'; Url = 'https://github.com/rexglue/rexglue-sdk.git'; Commit = 'f5337cd' },
    @{ Name = 'xenosrecomp'; Url = 'https://github.com/zolaware/reblue-XenosRecomp.git'; Commit = '339af41' },
    # Function names and module map only; see feasibility.md section 4.
    @{ Name = 'topspin4-decomp'; Url = 'https://github.com/g-guthrie/topspin4-decomp.git'; Commit = '553f783' }
)
foreach ($source in $sources) {
    $path = ".tools/$($source.Name)"
    if (!(Test-Path -LiteralPath "$path/.git")) {
        $null = Invoke-Hidden $git @('clone', $source.Url, $path)
        $null = Invoke-Hidden $git @('-C', $path, 'checkout', $source.Commit)
        $null = Invoke-Hidden $git @('-C', $path, 'submodule', 'update', '--init', '--recursive')
    }
    Write-Output "Cloned $($source.Name) @ $($source.Commit)"
}
# Git for Windows may check out symlinks as text. Materialize only these known libmspack links,
# keeping real symlinks and refusing to replace edited files.
$mspack = '.tools/rexglue-source/thirdparty/libmspack'
foreach ($name in @('cab.h', 'cabd.c', 'lzx.h', 'lzxd.c', 'macros.h',
    'mspack.h', 'mszip.h', 'mszipd.c', 'qtm.h', 'qtmd.c', 'readbits.h', 'readhuff.h', 'system.c', 'system.h')) {
    $destination = "$mspack/cabextract/mspack/$name"
    $target = "$mspack/libmspack/mspack/$name"
    if ((Get-Item -LiteralPath $destination).LinkType) { continue }
    if ((Get-Content -LiteralPath $destination -Raw).Trim() -eq "../../libmspack/mspack/$name") {
        Copy-Item -LiteralPath $target -Destination $destination
    } elseif ((Get-FileHash $destination).Hash -ne (Get-FileHash $target).Hash) {
        throw "Refusing to overwrite modified libmspack file: $destination"
    }
}

# Our changes to the upstream sources, in order (patches/README.md).
& "$PSScriptRoot/apply-patches.ps1"
Write-Output 'Local toolchain is ready. No system installation or PATH changes were made.'
