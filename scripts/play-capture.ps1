# Play on Xenia Edge or on our build yourself while the screen is recorded, for side-by-side checks.
#
#   pwsh scripts/play-capture.ps1 edge            # the Oracle, Xenia Edge
#   pwsh scripts/play-capture.ps1 port            # our build, Native
#
# Your own controller drives the game. Recording starts with the game and stops when you close
# it, or after -Minutes. It records the whole monitor (-Monitor, 0 = the first one) at 60 fps,
# with no sound, to analysis/capture/<edge|port>-<time>/video.mkv, with the game's log beside it.
# Needs ffmpeg on the PATH with an H.264 encoder (AMD, NVIDIA, Intel or x264).
param(
    [Parameter(Mandatory)][ValidateSet('edge', 'port')][string]$Game,
    [ValidateRange(1, 60)][int]$Minutes = 20,
    [ValidateRange(0, 8)][int]$Monitor = 0,
    [ValidateSet('h264_amf', 'h264_nvenc', 'h264_qsv', 'libx264')][string]$Encoder = 'h264_amf'
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = "$root/analysis/capture/$Game-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
if (!(Get-Command ffmpeg -ErrorAction SilentlyContinue)) { throw 'ffmpeg is not on the PATH' }
if (Get-Process xenia_edge, topspin4 -ErrorAction SilentlyContinue) { throw 'Edge or the game is already running; close it first.' }

if ($Game -eq 'edge') {
    $folder = "$root/.tools/xenia-edge"
    $exe = "$folder/xenia_edge.exe"
    $iso = Get-ChildItem "$root/.iso" -Filter '*.iso' | Select-Object -First 1
    if (!$iso) { throw 'No disc image under .iso/' }
    $arguments = @($iso.FullName)
} else {
    $folder = "$root/out/build/win-amd64-relwithdebinfo"
    $exe = "$folder/topspin4.exe"
    $arguments = @('--gpu_plugin=xenos', '--vulkan_device=-1', "--game_data_root=$root/gamedata",
        "--update_data_root=$root/updatedata", "--user_data_root=$root/userdata", "--cache_root=$root/cache",
        "--log_file=$out/runtime.log", '--log_flush_interval=1', '--ts4_renderer=native')
}
if (!(Test-Path $exe)) { throw "Missing: $exe" }
New-Item -ItemType Directory -Force $out | Out-Null

# ddagrab hands over GPU frames in BGRA, which the AMD encoder refuses: convert them on the CPU.
$grab = "ddagrab=output_idx=${Monitor}:framerate=60,hwdownload,format=bgra,format=nv12"
$record = [Diagnostics.ProcessStartInfo]::new('ffmpeg')
$record.UseShellExecute = $false
$record.RedirectStandardInput = $true
$record.CreateNoWindow = $true
foreach ($a in '-hide_banner', '-loglevel', 'error', '-filter_complex', $grab, '-c:v', $Encoder, '-b:v', '40M',
    '-t', "$($Minutes * 60)", '-y', "$out/video.mkv") { $record.ArgumentList.Add($a) }

$start = [Diagnostics.ProcessStartInfo]::new($exe)
$start.WorkingDirectory = $folder
$start.UseShellExecute = $false
$arguments | ForEach-Object { $start.ArgumentList.Add($_) }
$ffmpeg = $null
$process = [Diagnostics.Process]::Start($start)
try {
    $ffmpeg = [Diagnostics.Process]::Start($record)
    Write-Host "Recording monitor $Monitor. Close the game to stop (at most $Minutes minutes)."
    while (!$process.WaitForExit(500)) {
        if ($ffmpeg.HasExited) { Write-Host 'The recording has ended; the game is still yours to play.'; $process.WaitForExit(); break }
    }
} finally {
    if ($ffmpeg -and !$ffmpeg.HasExited) {
        # "q" lets ffmpeg finish the file.
        $ffmpeg.StandardInput.Write('q'); $ffmpeg.StandardInput.Close()
        if (!$ffmpeg.WaitForExit(10000)) { $ffmpeg.Kill() }
    }
    if ($Game -eq 'edge' -and (Test-Path "$folder/xenia.log")) { Copy-Item "$folder/xenia.log" "$out/xenia.log" }
}
if (!(Test-Path "$out/video.mkv")) { throw 'ffmpeg wrote no video (see its message above)' }
Get-Item "$out/video.mkv" | ForEach-Object { "$($_.FullName)  $([math]::Round($_.Length / 1MB)) MB" }
