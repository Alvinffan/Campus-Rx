#!/bin/bash
# Usage: Tools/claude/record_clips.sh "shot,shot,..."  — records the shots (TrailerRecorder) and encodes each to Recordings/clips/<nn_shot>.mp4
cd "$(dirname "$0")/../.."
# Leave any running play session first, so the bridge's answer belongs to this recording.
if [ "$(cat Temp/EditorBridge/state.txt 2>/dev/null)" = "playing" ]; then
  touch Temp/EditorBridge/stop
  for i in $(seq 1 120); do sleep 1; [ "$(cat Temp/EditorBridge/state.txt)" = "idle" ] && break; done
  sleep 3
fi
Tools/claude/ubridge.sh "trailer 7000 $1" > /dev/null 2>&1
# Wait until play mode has really ended before encoding.
for i in $(seq 1 720); do [ "$(cat Temp/EditorBridge/state.txt)" = "idle" ] && break; sleep 5; done
mkdir -p Recordings/clips
IFS=',' read -ra SHOTS <<< "$1"
for s in "${SHOTS[@]}"; do
  for d in Recordings/frames/*_"$s"; do
    [ -d "$d" ] || continue
    swift Tools/claude/frames_to_mp4.swift "$d" "Recordings/clips/$(basename "$d").mp4" 30
  done
done
