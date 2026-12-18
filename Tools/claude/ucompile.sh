#!/bin/zsh
# Trigger a Unity recompile through the EditorBridge and print new compile errors.
# Needs the Unity editor open on this project. Usage: Tools/claude/ucompile.sh
P=${0:A:h:h:h}
LOG=$P/Logs/Editor.log
N=$(( $(wc -l < $LOG | tr -d ' ') + 1 ))
mkdir -p $P/Temp/EditorBridge && rm -f $P/Temp/EditorBridge/result.txt
# Unity ignores cmd.txt while playing: ask it to leave play mode first (EditorBridge writes state.txt).
if [[ -f $P/Temp/EditorBridge/state.txt && "$(cat $P/Temp/EditorBridge/state.txt)" == playing ]]; then
  touch $P/Temp/EditorBridge/stop
  for i in {1..60}; do sleep 1; [[ "$(cat $P/Temp/EditorBridge/state.txt 2>/dev/null)" == idle ]] && break; done
fi
echo refresh > $P/Temp/EditorBridge/cmd.txt
for i in {1..90}; do
  sleep 2
  NEW=$(tail -n +$N $LOG)
  if echo "$NEW" | grep -qE "Scripting: successfully reloaded|error CS[0-9]+|Tundra build failed"; then
    sleep 2; break
  fi
  [[ -f $P/Temp/EditorBridge/result.txt ]] && ! echo "$NEW" | grep -q "Requested script compilation" && { echo "refresh done (no recompile needed)"; exit 0; }
done
NEW=$(tail -n +$N $LOG)
echo "$NEW" | grep -E "error CS[0-9]+" | sed -E 's#^.*Assets/#Assets/#' | sort -u | head -40
echo "$NEW" | grep -qE "error CS[0-9]+" && echo "COMPILE: FAILED" || { echo "$NEW" | grep -q "successfully reloaded" && echo "COMPILE: OK" || echo "COMPILE: no result yet (timeout)"; }
