#!/bin/zsh
# Send commands to the EditorBridge (Assets/_Project/Editor/Automation/EditorBridge.cs) and print the result.
# Usage: Tools/claude/ubridge.sh "menu Campus Rx/Stage 1/Build Campus From OSM" "open Assets/_Project/Scenes/Campus.unity" "playtest 130"
P=${0:A:h:h:h}/Temp/EditorBridge
mkdir -p $P && rm -f $P/result.txt
# Unity ignores cmd.txt while playing: ask it to leave play mode first (EditorBridge writes state.txt).
if [[ -f $P/state.txt && "$(cat $P/state.txt)" == playing ]]; then
  touch $P/stop
  for i in {1..60}; do sleep 1; [[ "$(cat $P/state.txt 2>/dev/null)" == idle ]] && break; done
fi
printf '%s\n' "$@" > $P/cmd.txt
for i in {1..300}; do sleep 2; [[ -f $P/result.txt ]] && { cat $P/result.txt; exit 0; }; done
echo "TIMEOUT waiting for bridge"; ls $P
