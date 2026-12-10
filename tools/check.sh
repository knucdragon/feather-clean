#!/bin/bash
# 리눅스에서 빠른 문법·형식 검사 (mono mcs + net48 참조 어셈블리). 실제 빌드는 GitHub Actions(윈도)에서 함
# 쓰는 법: tools/check.sh <참조 어셈블리 폴더>
set -e
R=${1:-/home/claude/netrefs}
cd "$(dirname "$0")/.."
REFS=""
for n in mscorlib System System.Core System.Xml System.Xaml WindowsBase PresentationCore PresentationFramework System.Management System.ServiceProcess Microsoft.CSharp System.Runtime.Serialization System.Windows.Forms System.Drawing; do REFS="$REFS -r:$R/$n.dll"; done
mcs -nostdlib -noconfig -langversion:7 -define:MCS_CHECK -target:winexe -lib:$R/Facades -r:$R/Facades/System.Runtime.dll $REFS -nowarn:1591,0414,0169,0649 -out:/tmp/FeatherClean_check.exe $(find src/FeatherClean -name '*.cs') 2>&1 | grep -E "error|warning CS0(108|114|162|168|219|252|253|659|665)" | sed 's#^src/FeatherClean/##' | head -${2:-60}
