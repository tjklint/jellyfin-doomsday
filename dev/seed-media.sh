#!/usr/bin/env bash
# Creates tiny 2-second placeholder videos named with TMDB ids, so the dev Jellyfin
# matches them to real metadata without needing real media. Needs ffmpeg.
set -euo pipefail
cd "$(dirname "$0")"
out=data/media/movies
mkdir -p "$out"

# "Title (Year) [tmdbid-N]" is Jellyfin's naming convention for a forced TMDB match.
titles=(
  "Iron Man (2008) [tmdbid-1726]"
  "The Incredible Hulk (2008) [tmdbid-1724]"
  "Captain America - The First Avenger (2011) [tmdbid-1771]"
  "The Avengers (2012) [tmdbid-24428]"
  "Guardians of the Galaxy (2014) [tmdbid-118340]"
  "Avengers - Infinity War (2018) [tmdbid-299536]"
  "Avengers - Endgame (2019) [tmdbid-299534]"
)

clip() {
  [ -f "$1" ] && return
  mkdir -p "$(dirname "$1")"
  ffmpeg -loglevel error -f lavfi -i color=c=black:s=320x180:d=2 -c:v libx264 -t 2 "$1"
  echo "created ${1#data/media/}"
}

for t in "${titles[@]}"; do
  clip "$out/$t/$t.mkv"
done

# A show split across two pack nodes (Loki S1 and S2), to exercise season filtering.
show="data/media/shows/Loki (2021) [tmdbid-84958]"
clip "$show/Season 01/Loki S01E01.mkv"
clip "$show/Season 01/Loki S01E02.mkv"
clip "$show/Season 02/Loki S02E01.mkv"

# Arrow season 3 and The Flash season 1 cross over at Flash E8 and Arrow E8, to try splitting a season by episode.
arrow="data/media/shows/Arrow (2012) [tmdbid-1412]"
flash="data/media/shows/The Flash (2014) [tmdbid-60735]"
for e in $(seq -w 1 12); do
  clip "$arrow/Season 03/Arrow S03E$e.mkv"
  clip "$flash/Season 01/The Flash S01E$e.mkv"
done

# Doctor Who: a season split where the First Doctor regenerates (S4 E8/E9), and specials from season 0.
who="data/media/shows/Doctor Who (1963) [tmdbid-121]"
clip "$who/Season 04/Doctor Who S04E08.mkv"
clip "$who/Season 04/Doctor Who S04E09.mkv"
new="data/media/shows/Doctor Who (2005) [tmdbid-57243]"
for e in 82 83 84; do clip "$new/Season 00/Doctor Who S00E$e.mkv"; done
