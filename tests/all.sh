#!/bin/sh
# 전체 시험. 서로 다른 파일을 쓰는 묶음끼리만 함께 돌린다
cd "$(dirname "$0")/.."; export APP="${APP:-./bin/Release/CutSmith.exe}"
g() { n=$1; shift; ( for x in "$@"; do case $x in *.py*) python -X utf8 tests/$x 2>&1 | grep -E "FAIL|실패|Error" | sed "s/^/$x: /";; ui*) python tests/hidden.py --exe="$(cygpath -wa "$APP")" --uitest tests/out/$x.txt tests/media/a_h264.mp4 tests/media/b_h264.mp4 $([ $x = ui_classic ] && echo --classic); grep -aE "FAIL|실패" tests/out/$x.txt | sed "s/^/$x: /";; *) sh tests/run.sh $x | sed "s/^/$x: /";; esac; done ) > tests/out/all_$n.txt 2>&1; }
case $1 in
 1) g a cuts cuts2 cuts3 quiet t_cuts.py & g b edits1 edits2 edits3 t_edits.py & g c seq1 seq2 seq3 seq4 t_seq.py & wait; cat tests/out/all_[abc].txt;;
 2) g d acts1 acts2 t_acts.py afx fxcheck & g e tools1 tools2 tools3 tools4 tools5 t_tools.py & g f smart1 smart2 smart3 t_smart.py prores & wait; cat tests/out/all_[def].txt;;
 4) sh tests/run.sh more1 & sh tests/run.sh more2 & sh tests/run.sh more3 & wait; sh tests/run.sh more4 & sh tests/run.sh more5 & sh tests/run.sh more6 & wait; sh tests/run.sh more7; sh tests/run.sh more8; python -X utf8 tests/t_more.py | grep -vE " ok ";;
 3) g h t_rec.py t_misc.py "t_lossless.py 1" "t_lossless.py 2" t_export.py & g i ui_now ui_classic & wait; cat tests/out/all_[hi].txt;;
 6) export PYTHONUTF8=1; python tests/t_still.py frame > tests/out/all_j.txt 2>&1 & python tests/t_still.py same > tests/out/all_k.txt 2>&1 & python tests/t_still.py pure life again place gpu > tests/out/all_l.txt 2>&1 & wait; python tests/t_still.py sound >> tests/out/all_l.txt 2>&1; cat tests/out/all_[jkl].txt | grep -vE " ok "; for x in scenes words branch labs; do python tests/t_$x.py | grep -vE " ok "; done; for x in still words branch labs; do python tests/hidden.py --exe="$(cygpath -wa "$APP")" --uitest tests/out/ui_$x.txt tests/media/a_h264.mp4 tests/out/still/mix.mp4 --$x; grep -aE "FAIL|실패" tests/out/ui_$x.txt; done; python tests/t_keys.py | grep -vE " ok |^ok"; python tests/t_layout.py | grep -vE " ok ";;
 5) python tests/t_first.py "${2:-bin/Release}" | grep -vE "^ok";;
esac
