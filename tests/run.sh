#!/bin/sh
# 편집 동작 시험: tests/run.sh 이름 → tests/이름.txt
cd "$(dirname "$0")/.."; : "${APP:=./bin/Release/CutSmith.exe}"; D=$(dirname "$APP"); [ -f "$D/portable.txt" ] || : > "$D/portable.txt"   # 설정을 사용자 폴더가 아니라 data\ 에
"${APP:-./bin/Release/CutSmith.exe}" run "tests/$1.txt" > "tests/out/$1.log" 2>&1; grep -aE "FAIL|실패|TIME|WHY|ORPH|\?\?|ADD|오류|Error" "tests/out/$1.log"
