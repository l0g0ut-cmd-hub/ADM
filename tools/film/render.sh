#!/bin/bash
# Снять ролик программой ADMFilm (сборка AdmCiBuild.BuildFilm) без видеокарты: Xvfb + Mesa llvmpipe → ffmpeg.
# render.sh <папка программы> <сценарий .film> <куда: .mp4 или папка/%04d.jpg> [ширина высота fps ss от до шаг]
set -e
P=$(realpath "$1"); S=$(realpath "$2"); O=$3; W=${4:-1920}; H=${5:-1080}; FPS=${6:-60}; SS=${7:-2}; A=${8:-0}; B=${9:-1000000}; ST=${10:-1}
T=$(mktemp -d); mkfifo "$T/v"
case "$O" in
  *.mp4) ENC="-c:v libx264 -preset slow -crf 14 -pix_fmt yuv420p -g $FPS -bf 2 -color_primaries bt709 -color_trc bt709 -colorspace bt709 -video_track_timescale 60000"; VF="vflip,scale=out_color_matrix=bt709:out_range=tv" ;;
  *) ENC="-q:v 3"; VF="vflip" ;;
esac
ffmpeg -hide_banner -loglevel error -y -f rawvideo -pix_fmt rgb24 -s ${W}x${H} -r $FPS -i "$T/v" -vf "$VF" $ENC "$O" & FF=$!
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe
R=0
xvfb-run -a -s "-screen 0 1920x1080x24" "$P/ADMFilm.x86_64" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile "$T/log" \
  -film "$S" -out "$T/v" -w $W -h $H -fps $FPS -ss $SS -from $A -to $B -step $ST -msaa ${MSAA:-2} >/dev/null 2>&1 || R=$?
wait $FF
grep -E "FILM|Exception|rror" "$T/log" | grep -v "^UnityEngine" | head -${LOGN:-60} || true
cp "$T/log" "${LOG:-/tmp/film.log}"; rm -rf "$T"; exit $R
