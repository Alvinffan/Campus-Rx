#!/bin/zsh
# Queued access to the one Unity editor when several agents work at once.
#   Tools/claude/uq.sh compile
#   Tools/claude/uq.sh bridge "cmd" ...
# The lock is a directory in Temp/; a lock older than 20 minutes is treated as stale.
D=${0:A:h}
L=${0:A:h:h:h}/Temp/claude-unity.lock
mkdir -p ${L:h}
while ! mkdir $L 2>/dev/null; do
  if [[ -d $L ]] && [[ $(( $(date +%s) - $(stat -f %m $L) )) -gt 1200 ]]; then rmdir $L 2>/dev/null; continue; fi
  sleep 3
done
trap 'rmdir $L 2>/dev/null' EXIT INT TERM
mode=$1; shift
case $mode in
  compile) $D/ucompile.sh ;;
  bridge) $D/ubridge.sh "$@" ;;
  *) echo "usage: uq.sh compile | uq.sh bridge \"cmd\" ..."; exit 2 ;;
esac
