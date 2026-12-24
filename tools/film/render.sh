#!/bin/bash
# Снять ролик программой ADMFilm (сборка AdmCiBuild.BuildFilm) без видеокарты: Xvfb + Mesa llvmpipe → fx (обработка) → ffmpeg.
# render.sh <папка программы> <сценарий .film> <куда: .mp4 или папка/%04d.jpg> [ширина высота fps ss от до шаг]
# Траектория — рядом: сценарий.film.path (tools/film/path.py). FX="ao=.8 dof=8 …" — настройки обработки, FX=no — без неё.
D=$(dirname "$(realpath "$0")"); P=$(realpath "$1"); S=$(realpath "$2"); O=$3; W=${4:-1920}; H=${5:-1080}; FPS=${6:-60}; SS=${7:-2}; A=${8:-0}; B=${9:-1000000}; ST=${10:-1}
T=$(mktemp -d); mkfifo "$T/v" "$T/x"; trap 'rm -rf "$T"' EXIT
gcc -O3 -march=native -ffast-math -fopenmp -o "$T/fx" "$D/fx.c" -lm || exit 9
case "$O" in
  *.mp4) ENC="-c:v libx264 -preset slow -crf 12 -aq-mode 3 -pix_fmt yuv420p -g $FPS -bf 2 -color_primaries bt709 -color_trc bt709 -colorspace bt709 -video_track_timescale 60000"; VF="scale=out_color_matrix=bt709:out_range=tv" ;;
  *) ENC="-q:v 2"; VF="null" ;;
esac
ffmpeg -hide_banner -loglevel error -y -f rawvideo -pix_fmt rgb24 -s ${W}x${H} -r $FPS -i "$T/x" -vf "$VF" $ENC "$O" & FF=$!
"$T/fx" $W $H "$S.path" $A $ST $FX < "$T/v" > "$T/x" & FX_=$!
export LIBGL_ALWAYS_SOFTWARE=1 GALLIUM_DRIVER=llvmpipe
R=0
xvfb-run -a -s "-screen 0 1920x1080x24" "$P/ADMFilm.x86_64" -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -logFile "$T/log" \
  -film "$S" -out "$T/v" -w $W -h $H -fps $FPS -ss $SS -from $A -to $B -step $ST -msaa ${MSAA:-1} -depth 1 >/dev/null 2>&1 || R=$?
wait $FX_ || R=8; wait $FF || R=7
grep -aE "^FILM|Exception" "$T/log" | head -${LOGN:-60} || true
cp "$T/log" "${LOG:-/tmp/film.log}"; exit $R
