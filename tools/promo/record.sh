#!/usr/bin/env bash
# Capture the unmodified game. The only save data used here lives in the temporary XDG directory.
set -euo pipefail
cd "$(dirname "$0")/../.."
: "${GODOT:?Set GODOT to the path of the Godot 4.5.1 .NET binary}"
scratch=$(mktemp -d)
trap 'rm -rf "$scratch"' EXIT
export XDG_DATA_HOME="$scratch/player" AFTERHOURS_FRAMES="$scratch/frames" LIBGL_ALWAYS_SOFTWARE=1
mkdir -p "$AFTERHOURS_FRAMES" out/media/captures
dotnet build AfterHours.csproj
"$GODOT" --headless --import
xvfb-run -a -s '-screen 0 1600x900x24' "$GODOT" --audio-driver Dummy --resolution 1280x720 \
  --fixed-fps 24 --disable-vsync --script "$PWD/tools/promo/capture.gd" 2>&1 | tee "$scratch/capture.log"
grep -qx 'CAPTURE_OK 1829' "$scratch/capture.log"
if grep -E '^(SCRIPT )?ERROR:' "$scratch/capture.log"; then exit 1; fi
cp "$AFTERHOURS_FRAMES"/*.webp out/media/captures/
# Use the game's own four cues in an edited mix, retaining original in-game timing.
version=$(tr -d '\r\n' < VERSION)
font=$(fc-match -f '%{file}' 'Noto Sans CJK SC')
test -n "$font"
ffmpeg -loglevel error -y -framerate 24 -start_number 0 -i "$AFTERHOURS_FRAMES/%05d.jpg" \
  -i assets/music/rain.ogg -i assets/music/friends.ogg -i assets/music/arcade.ogg -i assets/music/dawn.ogg \
  -filter_complex "
   [1:a]atrim=0:16,asetpts=PTS-STARTPTS,afade=t=in:d=0.55[a];
   [2:a]atrim=0:17,asetpts=PTS-STARTPTS[b];
   [3:a]atrim=0:16,asetpts=PTS-STARTPTS[c];
   [4:a]atrim=23:54,asetpts=PTS-STARTPTS[d];
   [a][b]acrossfade=d=1:c1=qsin:c2=qsin[ab];
   [ab][c]acrossfade=d=1:c1=qsin:c2=qsin[abc];
   [abc][d]acrossfade=d=1:c1=qsin:c2=qsin,atrim=0:76.208,volume=3dB,afade=t=out:st=74:d=2.2[mix];
   [0:v]scale=1280:720:in_range=full:out_range=tv,format=yuv420p,
   drawbox=x=0:y=0:w=iw:h=ih:color=0x031324@0.89:t=fill:enable='gte(n,1729)',
   drawtext=fontfile='$font':text='零 点 续 币':fontcolor=0xfff6e8:fontsize=82:x=(w-tw)/2:y=226:enable='gte(n,1729)',
   drawtext=fontfile='$font':text='WINDOWS   /   $version':fontcolor=0x78ecd4:fontsize=26:x=(w-tw)/2:y=368:enable='gte(n,1729)',
   drawtext=fontfile='$font':text='nilesthump.github.io/galgame/':fontcolor=0xffc87c:fontsize=32:x=(w-tw)/2:y=450:enable='gte(n,1729)',
   fade=t=in:d=0.4,fade=t=out:st=75.38:d=0.8[v]" \
  -map '[v]' -map '[mix]' -c:v libx264 -preset veryfast -crf 17 -pix_fmt yuv420p -movflags +faststart \
  -c:a aac -b:a 192k -metadata title="零点续币 · $version" out/media/trailer.mp4
ffmpeg -loglevel error -i out/media/trailer.mp4 -f null -
ffprobe -v error -show_entries stream=codec_name,nb_frames,duration,width,height out/media/trailer.mp4
test "$(ffprobe -v error -select_streams v -show_entries stream=nb_frames -of csv=p=0 out/media/trailer.mp4)" = 1829
for file in hero dialogue arcade jukebox choice; do test -s "out/media/captures/$file.webp"; done
