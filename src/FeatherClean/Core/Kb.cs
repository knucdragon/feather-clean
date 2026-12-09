using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace FeatherClean.Core
{
    /// <summary>판단 규칙 한 줄: 이름 패턴 → 순위·역할·지웠을 때 영향</summary>
    public sealed class KbEntry
    {
        public int Priority;
        public Regex Pattern;
        public string Role;
        public string Impact;
        public string Tag; // "보안 모듈" 등 묶음 이름
    }

    public sealed class KbResult
    {
        public int Priority;
        public string Role;
        public string Impact;
        public string Tag;
        public bool Matched;
    }

    /// <summary>
    /// 깃털 정리의 판단 기준 — 지난 'PC 정리 도우미'에서 실제 PC로 다듬은 규칙에 국내 금융·공공 보안 모듈을 더함.
    /// 순위: 1 바로 삭제 · 2 삭제 권장 · 3 안 쓰면 삭제 · 4 개발 도구 · 5 확인 후 결정 · 9 유지 · 0 판단 보류(규칙 없음)
    /// 앞에 있는 규칙이 먼저 맞음 → 꼭 지켜야 하는 것(회사 보안·드라이버)을 위에 둠
    /// </summary>
    public static class Kb
    {
        public const string SecurityTag = "보안 모듈";

        private static KbEntry E(int p, string pattern, string role, string impact, string tag = null)
        {
            return new KbEntry
            {
                Priority = p,
                Pattern = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled),
                Role = role,
                Impact = impact,
                Tag = tag,
            };
        }

        private const string SecImpact = "지워도 됨 — 은행·공공 사이트에서 필요하면 다시 설치하라고 안내함";

        // ─────────────────────────── 설치 프로그램 ───────────────────────────
        public static readonly List<KbEntry> Apps = new List<KbEntry>
        {
            // 9 · 회사·보안 — 먼저 걸러 냄
            E(9, @"Fasoo|DRM Client|Document SAFER|SoftCamp.*(Document|SHIELD)|DS Client|문서 ?보안", "회사 문서 보안(DRM)", "삭제 금지 — 회사 문서를 못 열 수 있음"),
            E(9, @"Genian|NAC Agent|Netclient|HAURI|ViRobot", "회사 네트워크 접속 관리(NAC)·보안", "삭제 금지 — 회사 네트워크 접속이 막힐 수 있음"),
            E(9, @"V3 Internet Security|V3 Endpoint|AhnLab Policy|Symantec Endpoint|Trend Micro|SentinelOne|CrowdStrike|Sophos|ESET Endpoint", "회사 백신·보안 관리", "삭제 금지 — 회사 보안 정책 위반"),
            E(9, @"Cisco (AnyConnect|Secure Client)|FortiClient|GlobalProtect|Pulse Secure|Ivanti Secure|SecuwaySSL|AXGATE", "회사 VPN", "삭제 금지 — 원격 근무 접속 불가"),

            // 2 · 국내 금융·공공 보안 모듈 (구라제거기 대상과 같은 계열)
            E(2, @"nProtect.*(Online Security|Netizen|AVS)|INCA Internet", "개인 방화벽·해킹 방지 (잉카인터넷)", SecImpact, SecurityTag),
            E(2, @"nProtect KeyCrypt|KeyCrypt", "키보드 입력 보안 (잉카인터넷)", SecImpact, SecurityTag),
            E(2, @"AhnLab Safe Transaction|ASTx|AhnLab Online Security", "금융 거래 해킹 방지 (안랩)", SecImpact, SecurityTag),
            E(2, @"TouchEn|RaonSecure|라온시큐어|KeySharp", "키보드 보안·인증서 (라온시큐어)", SecImpact, SecurityTag),
            E(2, @"IPinside|Interezen|인터리젠|LWS Agent", "단말기 정보 수집 — 부정 거래 탐지용 (인터리젠)", SecImpact, SecurityTag),
            E(2, @"Veraport|WIZVERA|위즈베라", "보안 프로그램 설치 관리자 (위즈베라)", SecImpact, SecurityTag),
            E(2, @"Delfino", "공동인증서·전자서명 (위즈베라)", SecImpact, SecurityTag),
            E(2, @"MagicLine|DreamSecurity|드림시큐리티", "공동인증서·전자서명 (드림시큐리티)", SecImpact, SecurityTag),
            E(2, @"AnySign|SoftForum|소프트포럼|한컴위드|XecureWeb|Xecure", "전자서명·암호화 (한컴위드)", SecImpact, SecurityTag),
            E(2, @"INISAFE|CrossWeb|CrossEX|INITECH|이니텍", "전자서명·보안 통합 설치 (이니텍)", SecImpact, SecurityTag),
            E(2, @"KSign|케이사인", "전자서명 (케이사인)", SecImpact, SecurityTag),
            E(2, @"SecureKeyStroke|SoftCamp|소프트캠프", "키보드 입력 보안 (소프트캠프)", SecImpact, SecurityTag),
            E(2, @"UniSign|CrossCert|한국전자인증", "공동인증서 (한국전자인증)", SecImpact, SecurityTag),
            E(2, @"SignKorea|코스콤", "공동인증서 (코스콤)", SecImpact, SecurityTag),
            E(2, @"yessign|금융결제원", "공동인증서 (금융결제원)", SecImpact, SecurityTag),
            E(2, @"UbiKey|유비키", "인증서 보관·이동 도구", SecImpact, SecurityTag),
            E(2, @"ePageSAFER|MarkAny|마크애니", "전자문서 출력 위변조 방지 (마크애니)", SecImpact, SecurityTag),
            E(2, @"ClipReport|Clip ?Report|RexpertViewer|OZ ?Viewer|OZViewer|UbiReport", "공공·민원 문서 출력 도구", SecImpact, SecurityTag),

            // 1 · 바로 삭제 (없어도 PC 동작에 영향 없음)
            E(1, @"Logi(tech)? Download Assistant|LogiDA", "로지텍 SW 설치 알림 도구 — 부팅 때 자동 실행", "키보드·마우스 동작에는 영향 없음"),
            E(1, @"CocoFetch", "올인원 동영상 다운로더", "다른 다운로더와 기능 중복"),
            E(1, @"^Microsoft Bing$|Microsoft\.BingSearch", "Bing 검색 바로가기 앱", "영향 없음"),
            E(1, @"^뉴스$|^News$|Microsoft\.BingNews|Microsoft News|MSN 뉴스", "MSN 뉴스 앱", "영향 없음"),
            E(1, @"^날씨$|Microsoft\.BingWeather|MSN Weather|MSN 날씨", "MSN 날씨 앱", "영향 없음"),
            E(1, @"Clipchamp", "MS 동영상 편집기", "영향 없음 — 필요하면 스토어에서 다시 설치"),
            E(1, @"^Family$|Microsoft Family|MicrosoftFamily", "MS 자녀 보호 앱", "자녀 계정 관리를 안 하면 영향 없음"),
            E(1, @"Power Automate", "MS 업무 자동화 도구", "자동화 흐름을 안 쓰면 영향 없음"),
            E(1, @"Solitaire|솔리테어", "카드 게임", "영향 없음"),
            E(1, @"Candy ?Crush|king\.com|Bubble Witch|March of Empires|Hidden City|Royal Revolt", "광고성 기본 설치 게임", "영향 없음"),
            E(1, @"Microsoft\.GetHelp|^도움 받기$|^Get Help$", "MS 도움말 앱", "영향 없음"),
            E(1, @"Microsoft\.Getstarted|^팁$|^Tips$", "윈도 팁 앱", "영향 없음"),
            E(1, @"Feedback Hub|피드백 허브|WindowsFeedbackHub", "MS에 의견 보내는 앱", "영향 없음"),
            E(1, @"^Microsoft\.People$|^사람$", "연락처 앱 (지원 종료)", "영향 없음"),
            E(1, @"Microsoft\.WindowsMaps|^지도$|^Maps$", "윈도 지도 앱 (지원 종료)", "영향 없음"),
            E(1, @"Skype", "인터넷 전화 (서비스 종료)", "영향 없음"),
            E(1, @"Cortana|549981C3F5F10", "음성 비서 (지원 종료)", "영향 없음"),
            E(1, @"Dev Home|DevHome", "개발자 대시보드 (지원 종료)", "영향 없음"),
            E(1, @"Microsoft\.Wallet|Microsoft\.Messaging|Microsoft\.OneConnect|Microsoft\.Office\.Sway|Microsoft\.MicrosoftOfficeHub", "MS 기본 번들 앱", "영향 없음"),
            E(1, @"PC Health Check|PC 상태 검사", "윈도 11 설치 가능 여부 검사 도구", "검사가 끝났으면 영향 없음"),
            E(1, @"Toolbar|툴바|Ask\.com|Babylon|알툴바|ALToolbar|줌툴바|ZumToolbar", "브라우저 툴바 (애드웨어 성격)", "영향 없음 — 브라우저가 가벼워짐"),
            E(1, @"Driver Booster|DriverPack|Driver Easy|Driver Updater|DriverMax|Driver Genius|Driver Talent|드라이버 ?업데이트", "드라이버 자동 업데이트 유틸", "삭제 권장 — 잘못된 드라이버 설치·광고 위험"),
            E(1, @"Advanced SystemCare|Reimage|PC Optimizer|Wise Care|Clean Master|Speed ?Up|PC Cleaner|Registry Cleaner|레지스트리 ?클리너|ByteFence|Segurazo|OneLaunch|Wave Browser|Shift Browser", "광고형 PC 최적화·번들 프로그램", "영향 없음 — 윈도 기본 기능과 깃털 정리로 충분"),
            E(1, @"Adobe Flash|Shockwave|Silverlight|QuickTime", "지원이 끝난 웹 플러그인", "삭제 권장 — 보안 업데이트 없음"),
            E(1, @"Java Auto Updater|Apple Software Update|Adobe Genuine|AdobeGC|McAfee WebAdvisor", "업데이트·정품 확인 보조 도구", "영향 없음"),
            E(1, @"uTorrent|µTorrent|BitTorrent", "토렌트 프로그램 (광고·번들 설치 포함)", "영향 없음 — 필요하면 qBittorrent 사용"),

            // 2 · 삭제 권장 (상주·보안)
            E(2, @"^APP Center$|GIGABYTE App Center|AppCenter", "기가바이트 메인보드 통합 유틸 — 늘 떠 있음, 자동 업데이트 보안 취약점 보도(2023)", "PC 동작 영향 없음. BIOS 업데이트는 Q-Flash 사용. EasyTune·SIV를 먼저 지우고 마지막에 삭제"),
            E(2, @"EasyTune", "기가바이트 오버클럭·튜닝 엔진", "영향 없음 — APP Center보다 먼저 삭제"),
            E(2, @"^SIV$|System Information Viewer", "기가바이트 시스템 정보·팬 제어 도구", "영향 없음 — 팬 설정은 BIOS에서 가능"),
            E(2, @"@BIOS|Gigabyte.*(Update|Utility)", "기가바이트 BIOS 업데이트 도구", "영향 없음"),
            E(2, @"Google Play Games|Google Play 게임즈", "PC용 구글 플레이 게임 — 서비스가 늘 떠 있음", "모바일 게임을 PC에서 안 하면 영향 없음"),
            E(2, @"^PC Manager$|Microsoft PC Manager", "MS PC 정리 도구 — 서비스가 늘 떠 있음", "깃털 정리와 기능 중복"),
            E(2, @"CCleaner|Avast Cleanup|AVG TuneUp|IObit|Glary|Ashampoo WinOptimizer|Auslogics", "광고·유료 유도가 있는 정리 프로그램", "깃털 정리와 기능 중복"),
            E(2, @"Avast (Free )?Antivirus|AVG (Free|AntiVirus)|Norton|McAfee|Avira|360 Total Security|Kaspersky Free", "개인용 백신(무료판·체험판)", "윈도 보안(Defender)과 중복 — 하나만 쓰는 게 가벼움"),
            E(2, @"Teams Machine-Wide Installer", "예전 팀즈 자동 설치 도우미", "새 팀즈와 별개 — 영향 없음"),
            E(2, @"Bonjour", "애플 기기 찾기 서비스 — 늘 떠 있음", "아이튠즈·애플 프린터를 안 쓰면 영향 없음"),
            E(2, @"Unicorn|유니콘", "HTTPS 우회 프로그램 — 늘 떠 있음", "우회가 필요할 때만 설치해 쓰는 것을 권장"),
            E(2, @"^NetFile", "기관·공공 사이트 대용량 파일 송수신 플러그인", "삭제해도 해당 사이트 접속 시 다시 설치 요구", SecurityTag),
            E(2, @"TeamViewer|AnyDesk|RustDesk|AnySupport|원격지원", "원격 제어 프로그램", "안 쓰면 삭제 권장 (보안)"),

            // 3 · 안 쓰면 삭제
            E(3, @"JDownloader", "오픈소스 다운로더 (자바 기반)", "안 쓰면 삭제. 중복 설치돼 있으면 하나 정리"),
            E(3, @"Internet Download Manager", "다운로드 가속기 (유료) — 실행 시 상주", "브라우저 다운로드 가속 기능만 사라짐"),
            E(3, @"qBittorrent|Free Download Manager|Motrix|FDM", "토렌트·다운로드 프로그램", "안 쓰면 영향 없음"),
            E(3, @"샤나인코더|ShanaEncoder|다음팟인코더|팟인코더", "동영상 인코더", "안 쓰면 영향 없음"),
            E(3, @"반디컷|Bandicut", "동영상 자르기·합치기", "안 쓰면 영향 없음"),
            E(3, @"반디캠|Bandicam|오캠|oCam", "화면 녹화", "게임 바(Win+G)·캡처 도구로 대체 가능"),
            E(3, @"알PDF|ALPDF", "PDF 뷰어·편집 (광고 포함)", "브라우저·한글·깃털 PDF로 PDF 열람 가능"),
            E(3, @"알집|ALZip", "압축 프로그램 (광고 포함)", "반디집·깃털집 등 다른 압축 프로그램과 중복"),
            E(3, @"알씨|ALSee", "이미지 뷰어 (광고 포함)", "다른 이미지 뷰어와 중복"),
            E(3, @"알캡처|ALCapture", "화면 캡처 (광고 포함)", "윈도 캡처 도구(Win+Shift+S)·깃털 캡처로 대체"),
            E(3, @"알약|ALYac|V3 Lite|AhnLab V3", "국산 백신(개인용)", "윈도 보안(Defender)과 중복 — 하나만 사용 권장"),
            E(3, @"곰플레이어|GOM Player|곰오디오|GOM Audio|곰캠|GOM Cam", "곰 계열 프로그램 (광고 포함)", "다른 플레이어로 대체 가능"),
            E(3, @"PhotoScape", "사진 편집기", "안 쓰면 영향 없음"),
            E(3, @"꿀뷰|HoneyView", "이미지 뷰어", "기본 사진 앱·깃털뷰로 대체 가능"),
            E(3, @"WinRAR", "압축 프로그램 (체험판 알림)", "다른 압축 프로그램이 있으면 영향 없음"),
            E(3, @"Java ?\d+ Update|Java\(TM\) \d|^Java \d", "자바 실행 환경 (오래된 버전)", "자바로 만든 프로그램을 안 쓰면 삭제 — 쓰면 최신 1개만"),
            E(3, @"Adobe Acrobat Reader|Adobe Reader", "PDF 뷰어", "브라우저·깃털 PDF로 대체 가능 — 서명 기능을 쓰면 유지"),
            E(3, @"Zoom|Webex|Google Meet", "화상회의 프로그램", "안 쓰면 영향 없음 — 웹에서도 참여 가능"),
            E(3, @"Dropbox|iCloud|MEGAsync|Naver ?MYBOX|네이버 마이박스", "클라우드 동기화", "동기화를 안 쓰면 영향 없음"),
            E(3, @"HP Support Assistant|Dell SupportAssist|Lenovo Vantage|MyASUS|Armoury Crate|MSI Center|Dragon Center", "제조사 관리 도구", "드라이버 업데이트 알림만 사라짐"),
            E(3, @"Intel.*Driver.*Support Assistant|Intel Driver & Support", "인텔 드라이버 업데이트 도우미", "드라이버는 그대로 — 알림만 사라짐"),
            E(3, @"GeForce Experience|NVIDIA App|NVIDIA FrameView", "엔비디아 녹화·드라이버 알림 도구", "그래픽 드라이버와 별개 — 지워도 화면 정상"),
            E(3, @"RGB Fusion|iCUE|SignalRGB|OpenRGB|Aura Sync", "RGB 조명 제어", "조명 제어만 불가 (기본 색상 유지)"),
            E(3, @"Wallpaper Engine|Lively Wallpaper", "움직이는 배경화면", "배경화면만 기본으로 바뀜"),
            E(3, @"Apple Mobile Device Support|iTunes", "아이폰 연결·백업", "아이폰을 PC에 연결하지 않으면 영향 없음"),
            E(3, @"DMM Player", "DMM 동영상 전용 플레이어", "DMM에서 산 영상을 보려면 유지"),
            E(3, @"eBaseball|PRO SPIRIT", "코나미 야구 게임", "안 하면 삭제"),
            E(3, @"Football Manager", "축구 감독 시뮬레이션 게임", "안 하면 삭제 (세이브 파일은 문서 폴더에 남음)"),
            E(3, @"FM Genie Scout|Genie Scout", "FM 선수 검색 보조 도구", "FM을 안 하면 삭제"),
            E(3, @"Epic Games Launcher", "에픽 게임 런처", "⚠ 지우면 에픽 게임 실행 불가"),
            E(3, @"Battle\.net|EA app|Origin|Ubisoft Connect|Uplay|GOG Galaxy|Riot Client", "게임 런처", "⚠ 해당 런처 게임 실행 불가"),
            E(3, @"^Steam$", "스팀 게임 런처", "⚠ 스팀 게임 실행 불가 — 게임 파일도 함께 지워질 수 있음"),
            E(3, @"Microsoft To Do|Microsoft\.Todos", "MS 할 일 관리 앱", "안 쓰면 영향 없음"),
            E(3, @"^XBOX$|Microsoft\.GamingApp|Microsoft\.XboxApp", "Xbox 앱 — PC Game Pass 게임 실행", "Game Pass를 안 쓰면 영향 없음"),
            E(3, @"Xbox Game Bar|XboxGamingOverlay|게임 바", "게임 바 (Win+G) — 녹화·성능 오버레이", "녹화 기능만 사라짐"),
            E(3, @"Microsoft Teams|MSTeams|^Teams", "MS 화상회의·메신저", "업무에서 안 쓰면 영향 없음"),
            E(3, @"휴대폰과 연결|Phone Link|YourPhone|모바일 장치|CrossDevice", "휴대폰 연동", "휴대폰 연동을 안 쓰면 영향 없음"),

            // 4 · 개발 도구
            E(4, @"Docker Desktop", "컨테이너 개발 도구 — 실행 시 메모리 많이 씀", "안 쓰면 삭제"),
            E(4, @"Java\(TM\) SE Development Kit|JDK|OpenJDK|Temurin|Zulu", "자바 개발 키트", "자바 개발을 안 하면 삭제"),
            E(4, @"Go Programming Language|^Rust|rustup|MSYS2|MinGW|Cygwin|Strawberry Perl|Ruby", "프로그래밍 언어 도구", "개발을 계속하면 유지"),
            E(4, @"Unity Hub|^Unity \d|Unreal Engine", "게임 엔진", "용량이 큼 — 안 쓰면 삭제"),
            E(4, @"IIS Express|SQL Server Management Studio|SQL Server \d+ (Express|Developer)|MySQL|PostgreSQL|MongoDB", "데이터베이스·웹 서버 개발 도구", "개발을 안 하면 삭제"),
            E(4, @"LM Studio|Ollama|Pinokio|GPT4All|^Jan$", "로컬 AI 모델 실행 도구 — 모델 파일 용량 큼", "안 쓰면 삭제 (모델 폴더도 청소에서 정리)"),
            E(4, @"Vulkan SDK", "그래픽(Vulkan) 개발 SDK", "게임 실행엔 불필요 — 실행용 구성요소는 그래픽 드라이버에 포함"),
            E(4, @"Windows SDK AddOn", "윈도 SDK 추가 구성요소", "윈도 SDK와 함께 정리"),
            E(4, @"Windows Software Development Kit|^Windows SDK", "윈도 앱 개발 SDK", "프로젝트가 쓰는 버전만 남김 (보통 최신 1개)"),
            E(4, @"Windows Driver Kit|^WDK", "윈도 드라이버 개발 키트", "드라이버 개발을 안 하면 삭제"),
            E(4, @"Visual Studio Build Tools", "C++ 빌드 도구", "VS Community와 대부분 중복 — 일부 파이썬 패키지 빌드에 필요할 수 있음"),
            E(4, @"Visual Studio (Community|Professional|Enterprise)", "통합 개발 환경 (IDE)", "개발을 계속하면 유지"),
            E(4, @"^vs_|Visual Studio Installer|Microsoft Visual Studio Setup|IntelliTrace|Visual Studio Tools", "Visual Studio 구성요소", "VS를 지울 때 함께 정리"),
            E(4, @"Microsoft Visual Studio Code|^Visual Studio Code", "코드 편집기", "개발을 계속하면 유지"),
            E(4, @"^CMake", "C/C++ 빌드 구성 도구", "개발을 계속하면 유지"),
            E(4, @"^Git( version|$)|Git for Windows|GitHub Desktop", "버전 관리 도구", "개발을 계속하면 유지"),
            E(4, @"Node\.js", "자바스크립트 실행 환경", "개발 도구(Claude Code 등)가 쓰면 유지"),
            E(4, @"Python Launcher", "py 명령 실행기", "파이썬과 함께 유지"),
            E(4, @"^Python \d", "파이썬 실행 환경", "여러 버전 중 안 쓰는 버전만 삭제"),
            E(4, @"Anaconda|Miniconda", "파이썬 데이터 분석 배포판", "용량이 큼 — 안 쓰면 삭제"),
            E(4, @"FFmpeg", "동영상 변환 엔진 (명령줄)", "yt-dlp·whisper 등이 쓰면 유지"),
            E(4, @"Android Studio|JetBrains|IntelliJ|PyCharm|WebStorm|Rider|CLion", "개발 IDE", "개발을 계속하면 유지"),

            // 5 · 확인 후 결정
            E(5, @"Locker_gui|AesLocker|EasyCrypt|FocusOnCrypt|VeraCrypt|Folder ?Lock|폴더 ?잠금|AxCrypt|Cryptomator|Wise Folder Hider|Secret Disk|시크릿 ?디스크", "파일·폴더 암호화 도구", "⚠ 이걸로 잠근 파일이 있으면 먼저 해제 후 삭제 — 그냥 지우면 파일을 못 열 수 있음"),
            E(5, @"ArtCraft|DeckCraft|GridCraft|PdfCraft", "Learning Machines LLC 제작 프로그램 — 공개 정보 부족", "직접 설치해 쓰면 유지, 설치한 기억이 없으면 삭제"),
            E(5, @"Microsoft Visual C\+\+ 2005", "오래된 C++ 실행 라이브러리", "오래된 프로그램이 쓸 수 있어 유지 권장"),

            // 9 · 유지
            E(9, @"Microsoft Visual C\+\+", "C++ 프로그램 실행 라이브러리", "삭제 금지 — 게임·프로그램 실행 오류 발생"),
            E(9, @"Microsoft \.NET|Windows Desktop Runtime|\.NET Desktop Runtime|ASP\.NET Core|\.NET Framework|Microsoft Edge WebView2", ".NET·웹뷰 실행 환경", "삭제 금지 — 이걸 쓰는 프로그램 실행 불가"),
            E(9, @"AMD Chipset Software", "메인보드 칩셋 드라이버", "삭제 금지 — USB·전원 관리 등 성능 저하"),
            E(9, @"AMD Install Manager", "AMD 드라이버 설치·제거 관리자", "칩셋 드라이버 관리에 필요 — 유지"),
            E(9, @"AMD Software|Radeon Software|AMD Radeon|AdvancedMicroDevicesInc.*Radeon", "AMD 그래픽 드라이버·설정", "삭제 금지 — 화면·게임 성능 저하"),
            E(9, @"NVIDIA (Graphics Driver|그래픽 드라이버|PhysX|HD Audio|USBC)|NVIDIA Control Panel", "엔비디아 그래픽 드라이버", "삭제 금지 — 화면 성능 저하"),
            E(9, @"Intel.*(Graphics|Management Engine|Chipset|Wireless|Bluetooth|Rapid Storage|Serial IO)", "인텔 드라이버", "삭제 금지 — 장치 기능 저하"),
            E(9, @"Realtek|Synaptics|ELAN|Dolby|DTS|Waves|Nahimic|Killer|Qualcomm|MediaTek|Broadcom|Thunderbolt", "장치 드라이버", "삭제 금지 — 소리·터치패드·네트워크 등 장치 기능 저하"),
            E(9, @"Microsoft (Update Health|Edge$|Edge Update)|Update for Windows|KB\d{6,}|Windows Subsystem|Microsoft Windows Desktop", "윈도 구성요소", "삭제 금지"),
            E(9, @"Microsoft (365|Office)|Microsoft\.Office|Hancom|한컴|한글 ?\d|HWP", "업무용 오피스", "유지"),
            E(9, @"카카오톡|KakaoTalk|Naver Whale|네이버 웨일|Google Chrome|Mozilla Firefox|Bandizip|반디집|PotPlayer|팟플레이어|7-Zip", "자주 쓰는 일반 프로그램", "쓰면 유지"),
            E(9, @"깃털|Feather(View|Player|Browser|Calendar|Capture|Find|Zip|Explorer|Launcher|Clean)", "깃털x 프로그램", "유지"),
            E(9, @"Google Drive|OneDrive", "클라우드 동기화", "쓰면 유지"),
            E(9, @"SQL Server.*(CLR Types|Management Objects)|ODBC Driver|OLE DB Driver|Microsoft Access database engine", "DB 연결 구성요소", "다른 프로그램이 사용 — 유지"),
            E(9, @"Logi Options|Logitech Options|G HUB|Logi Bolt|SetPoint", "로지텍 장치 설정 (버튼·DPI)", "삭제 시 장치 고급 설정 사용 불가"),
            E(9, @"원격 데스크톱 연결|Remote Desktop", "윈도 원격 접속 기본 도구", "유지"),
            E(9, @"캡처 도구|ScreenSketch|Snipping|메모장|Notepad|계산기|Calculator|^그림판$|^Microsoft\.Paint$|^사진$|Windows\.Photos|^터미널$|WindowsTerminal|Microsoft Store|WindowsStore|StorePurchase|SecHealthUI|Windows 보안|Windows Security", "윈도 기본 앱", "유지"),
            E(9, @"Microsoft OneNote|Microsoft\.Office\.OneNote", "MS 필기 앱", "오피스와 함께 쓰면 유지"),
        };

        // ─────────────────────────── 시작프로그램 ───────────────────────────
        // 1 잔재 삭제 · 2 끄기 권장 · 3 쓰는지에 따라 · 9 유지
        public static readonly List<KbEntry> Startup = new List<KbEntry>
        {
            E(9, @"SecurityHealth|Windows Security notification|Windows 보안 알림", "윈도 보안 알림 아이콘", "꺼도 백신 보호 기능은 정상 — 켜 두는 것을 권장"),
            E(9, @"Fasoo|DRM|Genian|NAC|V3 Internet|AhnLab Policy|SoftCamp.*Document", "회사 보안 프로그램", "끄지 말 것 — 회사 보안 정책"),
            E(9, @"Logi Options|LogiOptions|Logitech Options|G HUB|LGHUB|SetPoint", "로지텍 장치 버튼·DPI 설정 적용", "끄면 사용자 지정 버튼이 적용 안 됨"),
            E(9, @"OneDrive", "MS 클라우드 동기화", "끄면 동기화 중단 — 쓰면 유지"),
            E(9, @"Synaptics|ELAN|Touchpad|터치패드|Bluetooth|IntelGraphics|igfx|nvcpl|AMD Crash|AMD External|Realtek Audio Manager|RAVCpl|RAVBg", "장치 드라이버 보조 프로그램", "끄면 장치 기능 일부가 동작 안 할 수 있음"),
            E(9, @"깃털|Feather", "깃털x 프로그램", "필요해서 켜 둔 것 — 유지"),
            E(2, @"nProtect|ASTx|AhnLab Safe|TouchEn|IPinside|Veraport|WIZVERA|Delfino|MagicLine|AnySign|CrossEX|INISAFE|KSign|SecureKeyStroke|UniSign|ePageSAFER", "금융·공공 보안 모듈", "끄기 권장 — 은행·공공 사이트에 들어가면 필요할 때 다시 켜짐", SecurityTag),
            E(2, @"Logi(tech)? Download Assistant|LogiDA", "로지텍 SW 설치 알림 도구", "끄기 권장 — 프로그램 화면에서 삭제하면 깔끔"),
            E(2, @"ChatGPT", "AI 비서 앱", "끄기 권장 — 필요할 때 실행"),
            E(2, @"Steam", "스팀", "끄기 권장 — 게임할 때 실행"),
            E(2, @"EpicGamesLauncher|Epic Games", "에픽 게임 런처", "끄기 권장 — 게임할 때 실행"),
            E(2, @"Battle\.net|EADM|EA Desktop|Origin|Ubisoft|Riot|GOG Galaxy", "게임 런처", "끄기 권장 — 게임할 때 실행"),
            E(2, @"Discord|Spotify|Zoom|Teams|Skype|Telegram|WhatsApp", "메신저·음악 앱", "끄기 권장 — 필요할 때 실행"),
            E(2, @"ALPDF|알PDF|ALUpdate|ESTsoft|AlYac|알약 업데이트", "이스트소프트 프로그램 알림·업데이트", "끄기 권장"),
            E(2, @"AMD Noise Suppression", "AMD 마이크 잡음 제거", "안 쓰면 끄기"),
            E(2, @"MicrosoftEdgeAutoLaunch|Microsoft Edge", "엣지 미리 실행", "끄기 권장 — 엣지 첫 실행만 조금 느려짐"),
            E(2, @"PC Manager", "MS PC 정리 도구", "끄기 권장"),
            E(2, @"^XBOX$|GamingApp|XboxApp", "Xbox 앱", "끄기 권장"),
            E(2, @"^터미널$|Windows Terminal|WindowsTerminal", "윈도 터미널", "끄기 권장"),
            E(2, @"Adobe|AdobeGC|CCXProcess|Acrobat|iTunesHelper|jusched|Java Update|QuickTime|Apple Push", "업데이트·보조 상주 프로그램", "끄기 권장"),
            E(2, @"ApCent|APP Center|GIGABYTE|AORUS|EasyTune", "기가바이트 유틸", "끄기 권장 — 프로그램 화면에서 삭제 권장"),
            E(2, @"Google Play Games|GooglePlayGames", "구글 플레이 게임즈", "끄기 권장"),
            E(2, @"CCleaner|Driver Booster|Advanced SystemCare|IObit|Wise Care|Avast|AVG", "광고형 정리·최적화 상주", "끄기 권장"),
            E(2, @"GoogleUpdate|Google Update|Update Checker|Updater$|AutoUpdate", "업데이트 확인 도구", "끄기 권장 — 프로그램을 켤 때 스스로 업데이트 확인"),
            E(3, @"Google ?Drive|GoogleDriveFS", "구글 드라이브 동기화", "동기화를 쓰면 유지, 안 쓰면 끄기"),
            E(3, @"KakaoTalk|카카오톡", "메신저", "켜자마자 메시지를 받으려면 유지"),
            E(3, @"Internet Download Manager|IDMan", "다운로드 가속기", "브라우저 다운로드 가로채기를 쓰면 유지"),
            E(3, @"모바일 장치|Mobile devices|CrossDevice|Phone Link|YourPhone|휴대폰과 연결", "휴대폰 연동", "휴대폰 연동을 안 쓰면 끄기"),
            E(3, @"Radeon Software|AMD Software|RadeonSoftware|cncmd", "AMD 그래픽 설정 앱 (단축키·오버레이)", "꺼도 드라이버는 정상 — 오버레이를 안 쓰면 끄기"),
            E(3, @"Realtek HD Audio Universal Service|RtkAudUService", "Realtek 오디오 보조 서비스", "꺼도 소리 정상 — 잭 연결 알림 정도만 영향"),
            E(3, @"Claude", "AI 비서 앱", "필요할 때 실행해도 됨"),
            E(3, @"Locker_gui|AesLocker", "폴더 잠금 프로그램", "자동 잠금을 쓰면 유지"),
            E(3, @"Unicorn|유니콘", "HTTPS 우회 프로그램", "우회가 필요할 때만 실행"),
            E(3, @"NAVER MYBOX|MYBOX|Dropbox|iCloud", "클라우드 동기화", "동기화를 쓰면 유지"),
            E(3, @"Bandizip|PotPlayer|Daum|Naver|Whale|웨일", "일반 프로그램 보조 기능", "꺼도 프로그램 사용엔 지장 없음"),
        };

        // ─────────────────────────── 자동 시작 서비스(타사) ───────────────────────────
        public static readonly List<KbEntry> Services = new List<KbEntry>
        {
            E(9, @"Fasoo|DRM|Genian|NAC|V3|AhnLab Policy|SoftCamp.*Document|VPN|AnyConnect|Forti", "회사 보안 서비스", "유지 — 임의로 끄지 말 것"),
            E(9, @"Defender|Security Center|Sentinel|Kaspersky|McAfee|Norton|Avast|ESET|Sophos", "보안 서비스", "유지 — 임의로 끄지 말 것"),
            E(2, @"nProtect|ASTx|AhnLab Safe|TouchEn|IPinside|Veraport|WIZVERA|Delfino|MagicLine|AnySign|CrossEX|INISAFE|KSign|SecureKeyStroke|UniSign", "금융·공공 보안 모듈 서비스", "수동으로 바꾸기 권장 — 필요할 때 사이트가 다시 켬", SecurityTag),
            E(2, @"Google Play Games|GooglePlayGames|GPG", "구글 플레이 게임즈 서비스", "앱을 안 쓰면 수동으로 (앱을 지우면 함께 제거됨)"),
            E(2, @"PC Manager|PCManager", "MS PC Manager 서비스", "수동으로 바꿔도 됨 — 앱을 지우면 함께 제거됨"),
            E(2, @"GIGABYTE|Gigabyte|EasyTune|AppCenter|gdrv|AORUS|GCC", "기가바이트 유틸 서비스", "APP Center를 지우면 함께 제거됨"),
            E(2, @"TeamViewer|AnyDesk|RustDesk", "원격 제어 서비스", "안 쓰면 수동으로 (보안)"),
            E(2, @"Bonjour", "애플 기기 찾기 서비스", "애플 프로그램을 안 쓰면 수동으로"),
            E(2, @"CCleaner|IObit|Driver Booster|Advanced SystemCare", "광고형 정리 프로그램 서비스", "수동으로 바꾸기 권장"),
            E(3, @"Adobe|AGS|AGMService", "어도비 보조 서비스", "어도비 앱을 안 쓰면 수동으로"),
            E(3, @"Steam Client Service", "스팀 보조 서비스", "보통 수동 실행 — 그대로 둬도 됨"),
            E(3, @"Logi|Logitech", "로지텍 보조 서비스", "장치 설정 앱을 안 쓰면 수동으로"),
            E(3, @"Epic Online Services|EpicOnlineServices", "에픽 게임 보조 서비스", "게임 실행 때 자동으로 켜짐 — 수동으로 바꿔도 됨"),
            E(3, @"Google Update|GoogleUpdater|gupdate|Edge Update|edgeupdate|MicrosoftEdgeElevationService|Mozilla Maintenance", "브라우저 자동 업데이트", "유지 권장 — 보안 업데이트에 필요"),
            E(9, @"AMD|Radeon|ATI External|NVIDIA|Intel|Realtek|Synaptics|Dolby|DTS|Waves|Nahimic|Bluetooth|Killer|Qualcomm|MediaTek", "장치 드라이버 서비스", "유지 — 장치 기능에 필요"),
            E(9, @"Office|ClickToRun|Hancom|한컴|OneDrive|Google Drive|GoogleDriveFS", "업무 프로그램 서비스", "유지"),
            E(9, @"VMware|VirtualBox|Hyper-V|Docker|WSL", "가상화 서비스", "가상 머신을 쓰면 유지"),
        };

        // ─────────────────────────── 매칭 ───────────────────────────
        public static KbResult Match(List<KbEntry> list, string name, string publisher, string extra)
        {
            name = name ?? "";
            publisher = publisher ?? "";
            extra = extra ?? "";
            foreach (var e in list)
            {
                if (e.Pattern.IsMatch(name) || (publisher.Length > 0 && e.Pattern.IsMatch(publisher)) || (extra.Length > 0 && e.Pattern.IsMatch(extra)))
                    return new KbResult { Priority = e.Priority, Role = e.Role, Impact = e.Impact, Tag = e.Tag, Matched = true };
            }
            return new KbResult { Priority = 0, Role = "", Impact = "", Matched = false };
        }

        public static string AppPriorityLabel(int p)
        {
            switch (p)
            {
                case 1: return "바로 삭제";
                case 2: return "삭제 권장";
                case 3: return "안 쓰면 삭제";
                case 4: return "개발 도구";
                case 5: return "확인 후 결정";
                case 9: return "유지";
                default: return "판단 보류";
            }
        }

        public static string StartupPriorityLabel(int p)
        {
            switch (p)
            {
                case 1: return "잔재 — 삭제";
                case 2: return "끄기 권장";
                case 3: return "쓰는지에 따라";
                case 9: return "유지";
                default: return "판단 보류";
            }
        }
    }
}
