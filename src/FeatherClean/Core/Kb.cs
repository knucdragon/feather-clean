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
    /// 깃털클리너의 판단 기준 — 지난 'PC 정리 도우미'에서 실제 PC로 다듬은 규칙에 국내 금융·공공 보안 모듈을 더함.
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

        // 설명 문체: 해요체(~이에요, ~줘요). 국립국어원 번역투 점검 기준에 맞춰 '~에 의해', '~를 통해', '~에 있어서',
        // 조사 뒤 '의', '-시키다', 사물 주어 + 사람 동사, 외래어 남용을 피함. Impact 맨 앞 '⚠'는 화면에서 주의 색으로 바뀜.
        private const string SecImpact = "지워도 괜찮아요. 은행이나 공공 사이트에서 필요하면 다시 설치하라고 알려 줘요.";

        // ─────────────────────────── 설치 프로그램 ───────────────────────────
        public static readonly List<KbEntry> Apps = new List<KbEntry>
        {
            // 9 · 회사·보안 — 먼저 걸러 냄
            E(9, @"Fasoo|DRM Client|Document SAFER|SoftCamp.*(Document|SHIELD)|DS Client|문서 ?보안", "회사 문서를 암호로 지켜 주는 문서 보안 프로그램(DRM)이에요.", "⚠ 지우면 회사 문서를 열지 못할 수 있어요. 지우지 마세요."),
            E(9, @"Genian|NAC Agent|Netclient|HAURI|ViRobot", "회사 네트워크에 접속해도 되는 PC인지 확인하는 보안 프로그램이에요.", "⚠ 지우면 회사 네트워크에 접속하지 못할 수 있어요. 지우지 마세요."),
            E(9, @"V3 Internet Security|V3 Endpoint|AhnLab Policy|Symantec Endpoint|Trend Micro|SentinelOne|CrowdStrike|Sophos|ESET Endpoint", "회사가 관리하는 백신·보안 프로그램이에요.", "⚠ 지우면 회사 보안 규정에 어긋나요. 지우지 마세요."),
            E(9, @"Cisco (AnyConnect|Secure Client)|FortiClient|GlobalProtect|Pulse Secure|Ivanti Secure|SecuwaySSL|AXGATE", "회사 밖에서 회사 네트워크에 접속할 때 쓰는 VPN 프로그램이에요.", "⚠ 지우면 재택·외부 근무 때 회사에 접속할 수 없어요."),

            // 2 · 국내 금융·공공 보안 프로그램
            E(2, @"nProtect.*(Online Security|Netizen|AVS)|INCA Internet", "인터넷뱅킹에 접속할 때 설치되는 개인 PC 방화벽이에요. 실시간으로 해킹을 막아 줘요(잉카인터넷).", SecImpact, SecurityTag),
            E(2, @"nProtect KeyCrypt|KeyCrypt", "키보드로 입력하는 정보를 암호화해 지켜 주는 키보드 보안 프로그램이에요(잉카인터넷).", SecImpact, SecurityTag),
            E(2, @"AhnLab Safe Transaction|ASTx|AhnLab Online Security", "인터넷뱅킹을 하는 동안 해킹을 막아 주는 보안 프로그램이에요(안랩).", SecImpact, SecurityTag),
            E(2, @"TouchEn|RaonSecure|라온시큐어|KeySharp", "키보드로 입력하는 정보를 암호화해 지켜 주는 키보드 보안 프로그램이에요(라온시큐어).", SecImpact, SecurityTag),
            E(2, @"IPinside|Interezen|인터리젠|LWS Agent", "인터넷뱅킹 접속 정보를 확인해 해킹·부정 접속을 막는 보안로그 프로그램이에요(인터리젠).", SecImpact, SecurityTag),
            E(2, @"Delfino", "공동인증서로 로그인하거나 전자서명할 때 쓰는 프로그램이에요(위즈베라).", SecImpact, SecurityTag),
            E(2, @"Veraport|WIZVERA|위즈베라", "은행·공공 사이트에 필요한 보안 프로그램을 한 번에 설치하고 관리해 주는 통합 설치 관리 프로그램이에요(위즈베라).", SecImpact, SecurityTag),
            E(2, @"MagicLine|DreamSecurity|드림시큐리티", "공동인증서로 로그인하거나 전자서명할 때 쓰는 프로그램이에요(드림시큐리티).", SecImpact, SecurityTag),
            E(2, @"AnySign|SoftForum|소프트포럼|한컴위드|XecureWeb|Xecure", "전자서명과 암호화를 맡는 프로그램이에요(한컴위드).", SecImpact, SecurityTag),
            E(2, @"INISAFE|CrossWeb|CrossEX|INITECH|이니텍", "전자서명과 보안 기능을 한 번에 설치하고 실행해 주는 프로그램이에요(이니텍).", SecImpact, SecurityTag),
            E(2, @"KSign|케이사인", "전자서명 프로그램이에요(케이사인).", SecImpact, SecurityTag),
            E(2, @"SecureKeyStroke|SoftCamp|소프트캠프", "키보드로 입력하는 정보를 지켜 주는 키보드 보안 프로그램이에요(소프트캠프).", SecImpact, SecurityTag),
            E(2, @"UniSign|CrossCert|한국전자인증", "공동인증서 프로그램이에요(한국전자인증).", SecImpact, SecurityTag),
            E(2, @"SignKorea|코스콤", "공동인증서 프로그램이에요(코스콤).", SecImpact, SecurityTag),
            E(2, @"yessign|금융결제원", "공동인증서 프로그램이에요(금융결제원).", SecImpact, SecurityTag),
            E(2, @"UbiKey|유비키", "인증서를 보관하거나 다른 기기로 옮길 때 쓰는 도구예요.", SecImpact, SecurityTag),
            E(2, @"ePageSAFER|MarkAny|마크애니", "민원 서류를 출력할 때 위조와 변조를 막아 주는 프로그램이에요(마크애니).", SecImpact, SecurityTag),
            E(2, @"ClipReport|Clip ?Report|RexpertViewer|OZ ?Viewer|OZViewer|UbiReport", "공공·민원 사이트에서 문서를 보여 주고 출력하는 도구예요.", SecImpact, SecurityTag),

            // 1 · 바로 삭제 (없어도 PC 동작에 영향 없음)
            E(1, @"Logi(tech)? Download Assistant|LogiDA", "로지텍 프로그램 설치를 권하는 알림 도구예요. 윈도우를 시작할 때마다 자동으로 실행돼요.", "지워도 키보드와 마우스는 그대로 잘 돼요."),
            E(1, @"CocoFetch", "여러 사이트의 동영상을 내려받는 프로그램이에요.", "다른 다운로더와 하는 일이 겹쳐요. 지워도 괜찮아요."),
            E(1, @"^Microsoft Bing$|Microsoft\.BingSearch", "Bing 검색을 여는 바로 가기 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"^뉴스$|^News$|Microsoft\.BingNews|Microsoft News|MSN 뉴스", "MSN 뉴스를 보여 주는 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"^날씨$|Microsoft\.BingWeather|MSN Weather|MSN 날씨", "MSN 날씨를 보여 주는 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Clipchamp", "마이크로소프트 동영상 편집기예요.", "지워도 괜찮아요. 필요하면 스토어에서 다시 받을 수 있어요."),
            E(1, @"^Family$|Microsoft Family|MicrosoftFamily", "자녀 계정을 관리하는 MS 앱이에요.", "자녀 계정을 관리하지 않으면 지워도 괜찮아요."),
            E(1, @"Power Automate", "반복 작업을 자동으로 처리하는 MS 도구예요.", "자동화 기능을 쓰지 않으면 지워도 괜찮아요."),
            E(1, @"Solitaire|솔리테어", "윈도우에 기본으로 설치돼 있는 카드 게임이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Candy ?Crush|king\.com|Bubble Witch|March of Empires|Hidden City|Royal Revolt", "광고 목적으로 미리 설치돼 있는 게임이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Microsoft\.GetHelp|^도움 받기$|^Get Help$", "MS 도움말 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Microsoft\.Getstarted|^팁$|^Tips$", "윈도우 사용 요령을 알려 주는 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Feedback Hub|피드백 허브|WindowsFeedbackHub", "MS에 의견을 보내는 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"^Microsoft\.People$|^사람$", "연락처 앱이에요. 지원이 끝났어요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Microsoft\.WindowsMaps|^지도$|^Maps$", "윈도우 지도 앱이에요. 지원이 끝났어요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Skype", "인터넷 전화 프로그램이에요. 서비스가 끝났어요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Cortana|549981C3F5F10", "음성 비서예요. 지원이 끝났어요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Dev Home|DevHome", "개발자용 현황판 앱이에요. 지원이 끝났어요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"Microsoft\.Wallet|Microsoft\.Messaging|Microsoft\.OneConnect|Microsoft\.Office\.Sway|Microsoft\.MicrosoftOfficeHub", "윈도우에 기본으로 설치돼 있는 MS 앱이에요.", "지워도 PC에 영향을 주지 않아요."),
            E(1, @"PC Health Check|PC 상태 검사", "이 PC를 윈도우 11로 업그레이드할 수 있는지 검사하는 도구예요.", "검사를 마쳤다면 지워도 괜찮아요."),
            E(1, @"Toolbar|툴바|Ask\.com|Babylon|알툴바|ALToolbar|줌툴바|ZumToolbar", "브라우저에 붙어 광고나 검색창을 띄우는 툴바예요.", "지우면 브라우저가 가벼워져요."),
            E(1, @"Driver Booster|DriverPack|Driver Easy|Driver Updater|DriverMax|Driver Genius|Driver Talent|드라이버 ?업데이트", "드라이버를 자동으로 바꿔 주는 도구예요.", "맞지 않는 드라이버를 설치하거나 광고를 띄울 수 있어서 지우는 편이 좋아요."),
            E(1, @"Advanced SystemCare|Reimage|PC Optimizer|Wise Care|Clean Master|Speed ?Up|PC Cleaner|Registry Cleaner|레지스트리 ?클리너|ByteFence|Segurazo|OneLaunch|Wave Browser|Shift Browser", "광고를 띄우거나 다른 프로그램을 설치할 때 함께 설치되는 PC 최적화 프로그램이에요.", "윈도우 기본 기능과 깃털클리너로 충분해요. 지워도 괜찮아요."),
            E(1, @"Adobe Flash|Shockwave|Silverlight|QuickTime", "지원이 끝난 웹 추가 기능이에요.", "보안 업데이트가 더는 나오지 않아서 지우는 편이 안전해요."),
            E(1, @"Java Auto Updater|Apple Software Update|Adobe Genuine|AdobeGC|McAfee WebAdvisor", "업데이트나 정품 여부를 확인하는 보조 도구예요.", "지워도 원래 프로그램은 그대로 쓸 수 있어요."),
            E(1, @"uTorrent|µTorrent|BitTorrent", "광고가 나오고 다른 프로그램을 함께 설치하는 토렌트 프로그램이에요.", "지워도 괜찮아요. 토렌트가 필요하면 광고 없는 qBittorrent를 쓰세요."),

            // 2 · 삭제 권장 (늘 떠 있거나 보안 문제가 있는 것)
            E(2, @"^APP Center$|GIGABYTE App Center|AppCenter", "기가바이트 메인보드 통합 도구예요. 백그라운드에 늘 상주하고, 2023년에 자동 업데이트 보안 문제가 알려졌어요.", "지워도 PC 동작에는 영향을 주지 않아요. BIOS 업데이트는 Q-Flash로 하면 되고, EasyTune·SIV를 먼저 지운 뒤 마지막에 지우세요."),
            E(2, @"EasyTune", "기가바이트 오버클럭·성능 조절 도구예요.", "APP Center보다 먼저 지우세요. 지워도 PC에 영향을 주지 않아요."),
            E(2, @"^SIV$|System Information Viewer", "기가바이트 시스템 정보·팬 조절 도구예요.", "팬 설정은 BIOS에서 할 수 있어요. 지워도 괜찮아요."),
            E(2, @"@BIOS|Gigabyte.*(Update|Utility)", "기가바이트 BIOS 업데이트 도구예요.", "지워도 PC에 영향을 주지 않아요."),
            E(2, @"Google Play Games|Google Play 게임즈", "PC에서 모바일 게임을 하는 구글 플레이 게임즈예요. 서비스가 백그라운드에 늘 상주해요.", "PC에서 모바일 게임을 하지 않으면 지워도 괜찮아요."),
            E(2, @"^PC Manager$|Microsoft PC Manager", "MS가 만든 PC 정리 도구예요. 서비스가 백그라운드에 늘 상주해요.", "깃털클리너와 하는 일이 겹쳐요. 지워도 괜찮아요."),
            E(2, @"CCleaner|Avast Cleanup|AVG TuneUp|IObit|Glary|Ashampoo WinOptimizer|Auslogics", "광고를 띄우거나 유료 결제를 권하는 정리 프로그램이에요.", "깃털클리너와 하는 일이 겹쳐요. 지워도 괜찮아요."),
            E(2, @"Avast (Free )?Antivirus|AVG (Free|AntiVirus)|Norton|McAfee|Avira|360 Total Security|Kaspersky Free", "개인용 백신(무료판·체험판)이에요.", "Windows 보안(Defender)과 하는 일이 겹쳐요. 백신은 하나만 써야 PC가 가벼워요."),
            E(2, @"Teams Machine-Wide Installer", "예전 팀즈를 자동으로 설치해 주던 도우미예요.", "새 팀즈와는 따로라서 지워도 괜찮아요."),
            E(2, @"Bonjour", "같은 네트워크의 애플 기기를 찾는 서비스예요. 백그라운드에 늘 상주해요.", "아이튠즈나 애플 프린터를 쓰지 않으면 지워도 괜찮아요."),
            E(2, @"Unicorn|유니콘", "HTTPS 차단을 우회하는 프로그램이에요. 백그라운드에 늘 상주해요.", "우회가 필요할 때만 설치해서 쓰는 편이 좋아요."),
            E(2, @"^NetFile", "기관·공공 사이트에서 큰 파일을 주고받을 때 쓰는 추가 기능이에요.", "지워도 그 사이트에 들어가면 다시 설치하라고 알려 줘요.", SecurityTag),
            E(2, @"TeamViewer|AnyDesk|RustDesk|AnySupport|원격지원", "다른 곳에서 이 PC를 원격으로 조종하는 프로그램이에요.", "쓰지 않으면 보안을 위해 지우는 편이 좋아요."),

            // 3 · 안 쓰면 삭제
            E(3, @"JDownloader", "자바로 만든 무료 다운로더예요.", "쓰지 않으면 지워도 괜찮아요. 두 개 설치돼 있으면 하나만 남기세요."),
            E(3, @"Internet Download Manager", "다운로드 속도를 높여 주는 유료 프로그램이에요. 실행하면 백그라운드에 계속 상주해요.", "지우면 브라우저 다운로드를 빠르게 받는 기능만 사라져요."),
            E(3, @"qBittorrent|Free Download Manager|Motrix|FDM", "토렌트·다운로드 프로그램이에요.", "쓰지 않으면 지워도 괜찮아요."),
            E(3, @"샤나인코더|ShanaEncoder|다음팟인코더|팟인코더", "동영상 형식을 바꾸는 인코더예요.", "쓰지 않으면 지워도 괜찮아요."),
            E(3, @"반디컷|Bandicut", "동영상을 자르고 합치는 프로그램이에요.", "쓰지 않으면 지워도 괜찮아요."),
            E(3, @"반디캠|Bandicam|오캠|oCam", "화면을 녹화하는 프로그램이에요.", "윈도우 게임 바(Win+G)나 캡처 도구로도 녹화할 수 있어요."),
            E(3, @"알PDF|ALPDF", "광고가 나오는 PDF 뷰어·편집기예요.", "PDF는 브라우저·한글·깃털 PDF로도 열 수 있어요."),
            E(3, @"알집|ALZip", "광고가 나오는 압축 프로그램이에요.", "반디집·깃털집 같은 다른 압축 프로그램과 하는 일이 겹쳐요."),
            E(3, @"알씨|ALSee", "광고가 나오는 이미지 뷰어예요.", "다른 이미지 뷰어와 하는 일이 겹쳐요."),
            E(3, @"알캡처|ALCapture", "광고가 나오는 화면 캡처 프로그램이에요.", "윈도우 캡처 도구(Win+Shift+S)나 깃털 캡처로 바꿔 쓸 수 있어요."),
            E(3, @"알약|ALYac|V3 Lite|AhnLab V3", "개인용 국산 백신이에요.", "Windows 보안(Defender)과 하는 일이 겹쳐요. 백신은 하나만 쓰는 편이 좋아요."),
            E(3, @"곰플레이어|GOM Player|곰오디오|GOM Audio|곰캠|GOM Cam", "광고가 나오는 곰 시리즈 프로그램이에요.", "다른 플레이어로 바꿔 쓸 수 있어요."),
            E(3, @"PhotoScape", "사진 편집 프로그램이에요.", "쓰지 않으면 지워도 괜찮아요."),
            E(3, @"꿀뷰|HoneyView", "이미지 뷰어예요.", "기본 사진 앱이나 깃털뷰로 바꿔 쓸 수 있어요."),
            E(3, @"WinRAR", "체험판 알림이 뜨는 압축 프로그램이에요.", "다른 압축 프로그램이 있으면 지워도 괜찮아요."),
            E(3, @"Java ?\d+ Update|Java\(TM\) \d|^Java \d", "자바로 만든 프로그램을 돌리는 실행 환경이에요. 오래된 버전이에요.", "자바 프로그램을 쓰지 않으면 지워도 돼요. 쓴다면 최신 버전 하나만 남기세요."),
            E(3, @"Adobe Acrobat Reader|Adobe Reader", "PDF 뷰어예요.", "브라우저나 깃털 PDF로 바꿔 쓸 수 있어요. 전자서명 기능을 쓴다면 남겨 두세요."),
            E(3, @"Zoom|Webex|Google Meet", "화상 회의 프로그램이에요.", "쓰지 않으면 지워도 괜찮아요. 웹 브라우저로도 회의에 들어갈 수 있어요."),
            E(3, @"Dropbox|iCloud|MEGAsync|Naver ?MYBOX|네이버 마이박스", "PC 파일을 클라우드 저장 공간과 동기화해 주는 프로그램이에요.", "동기화를 쓰지 않으면 지워도 괜찮아요."),
            E(3, @"HP Support Assistant|Dell SupportAssist|Lenovo Vantage|MyASUS|Armoury Crate|MSI Center|Dragon Center", "PC 제조사가 미리 설치해 둔 관리 도구예요.", "지워도 드라이버 업데이트 알림만 사라져요."),
            E(3, @"Intel.*Driver.*Support Assistant|Intel Driver & Support", "인텔 드라이버 업데이트를 알려 주는 도우미예요.", "지워도 드라이버는 그대로 있고 알림만 사라져요."),
            E(3, @"GeForce Experience|NVIDIA App|NVIDIA FrameView", "엔비디아 게임 녹화·드라이버 알림 도구예요.", "그래픽 드라이버와는 따로라서 지워도 화면은 그대로예요."),
            E(3, @"RGB Fusion|iCUE|SignalRGB|OpenRGB|Aura Sync", "RGB 조명을 조절하는 프로그램이에요.", "지우면 조명 색만 기본으로 돌아가요."),
            E(3, @"Wallpaper Engine|Lively Wallpaper", "움직이는 배경 화면 프로그램이에요.", "지우면 배경 화면만 기본으로 바뀌어요."),
            E(3, @"Apple Mobile Device Support|iTunes", "아이폰을 PC에 연결하고 백업하는 프로그램이에요.", "아이폰을 PC에 연결하지 않으면 지워도 괜찮아요."),
            E(3, @"DMM Player", "DMM 동영상 전용 플레이어예요.", "DMM에서 산 영상을 보려면 남겨 두세요."),
            E(3, @"eBaseball|PRO SPIRIT", "코나미 야구 게임이에요.", "하지 않으면 지워도 괜찮아요."),
            E(3, @"Football Manager", "축구 감독 시뮬레이션 게임이에요.", "하지 않으면 지워도 괜찮아요. 저장 파일은 문서 폴더에 남아요."),
            E(3, @"FM Genie Scout|Genie Scout", "FM 선수를 찾아 주는 보조 도구예요.", "FM을 하지 않으면 지워도 괜찮아요."),
            E(3, @"Epic Games Launcher", "에픽 게임즈에서 받은 게임을 켜 주는 프로그램(런처)이에요.", "⚠ 지우면 에픽에서 받은 게임을 실행할 수 없어요."),
            E(3, @"Battle\.net|EA app|Origin|Ubisoft Connect|Uplay|GOG Galaxy|Riot Client", "게임을 켜 주는 프로그램(런처)이에요.", "⚠ 지우면 이 런처로 받은 게임을 실행할 수 없어요."),
            E(3, @"^Steam$", "스팀 게임을 켜 주는 프로그램(런처)이에요.", "⚠ 지우면 스팀 게임을 실행할 수 없고, 게임 파일도 함께 지워질 수 있어요."),
            E(3, @"Microsoft To Do|Microsoft\.Todos", "MS 할 일 관리 앱이에요.", "쓰지 않으면 지워도 괜찮아요."),
            E(3, @"^XBOX$|Microsoft\.GamingApp|Microsoft\.XboxApp", "PC 게임 패스 게임을 켜는 Xbox 앱이에요.", "게임 패스를 쓰지 않으면 지워도 괜찮아요."),
            E(3, @"Xbox Game Bar|XboxGamingOverlay|게임 바", "게임 바(Win+G)예요. 화면을 녹화하거나 게임 중에 성능을 보여 줘요.", "지우면 녹화 기능만 사라져요."),
            E(3, @"Microsoft Teams|MSTeams|^Teams", "MS 화상 회의·메신저 프로그램이에요.", "업무에 쓰지 않으면 지워도 괜찮아요."),
            E(3, @"휴대폰과 연결|Phone Link|YourPhone|모바일 장치|CrossDevice", "휴대폰과 PC를 연결하는 앱이에요.", "휴대폰 연결을 쓰지 않으면 지워도 괜찮아요."),

            // 4 · 개발 도구
            E(4, @"Docker Desktop", "컨테이너 개발 도구예요. 켜 두면 메모리를 많이 써요.", "쓰지 않으면 지워도 괜찮아요."),
            E(4, @"Java\(TM\) SE Development Kit|JDK|OpenJDK|Temurin|Zulu", "자바 개발 도구 모음(JDK)이에요.", "자바 개발을 하지 않으면 지워도 괜찮아요."),
            E(4, @"Go Programming Language|^Rust|rustup|MSYS2|MinGW|Cygwin|Strawberry Perl|Ruby", "프로그래밍 언어 도구예요.", "개발을 계속한다면 남겨 두세요."),
            E(4, @"Unity Hub|^Unity \d|Unreal Engine", "게임 엔진이에요. 용량이 커요.", "쓰지 않으면 지우는 편이 좋아요."),
            E(4, @"IIS Express|SQL Server Management Studio|SQL Server \d+ (Express|Developer)|MySQL|PostgreSQL|MongoDB", "데이터베이스·웹 서버 개발 도구예요.", "개발을 하지 않으면 지워도 괜찮아요."),
            E(4, @"LM Studio|Ollama|Pinokio|GPT4All|^Jan$", "PC에서 AI 모델을 돌리는 도구예요. 모델 파일 용량이 커요.", "쓰지 않으면 지워도 괜찮아요. 모델 폴더는 '청소'에서 함께 정리할 수 있어요."),
            E(4, @"Vulkan SDK", "그래픽(Vulkan) 개발 도구 모음이에요.", "게임을 하는 데는 필요 없어요. 실행에 필요한 부분은 그래픽 드라이버에 들어 있어요."),
            E(4, @"Windows SDK AddOn", "윈도우 개발 도구 모음(SDK)에 딸린 추가 구성 요소예요.", "윈도우 SDK를 지울 때 함께 지우세요."),
            E(4, @"Windows Software Development Kit|^Windows SDK", "윈도우 앱을 만들 때 쓰는 개발 도구 모음(SDK)이에요.", "프로젝트에서 쓰는 버전만 남기세요. 보통 최신 버전 하나면 충분해요."),
            E(4, @"Windows Driver Kit|^WDK", "윈도우 드라이버를 만드는 개발 도구예요.", "드라이버 개발을 하지 않으면 지워도 괜찮아요."),
            E(4, @"Visual Studio Build Tools", "C++ 프로그램을 빌드하는 도구예요.", "Visual Studio와 대부분 겹치지만, 일부 파이썬 패키지를 설치할 때 필요할 수 있어요."),
            E(4, @"Visual Studio (Community|Professional|Enterprise)", "통합 개발 프로그램(IDE)이에요.", "개발을 계속한다면 남겨 두세요."),
            E(4, @"^vs_|Visual Studio Installer|Microsoft Visual Studio Setup|IntelliTrace|Visual Studio Tools", "Visual Studio 구성 요소예요.", "Visual Studio를 지울 때 함께 지우세요."),
            E(4, @"Microsoft Visual Studio Code|^Visual Studio Code", "코드 편집기예요.", "개발을 계속한다면 남겨 두세요."),
            E(4, @"^CMake", "C/C++ 빌드 설정 도구예요.", "개발을 계속한다면 남겨 두세요."),
            E(4, @"^Git( version|$)|Git for Windows|GitHub Desktop", "소스 코드 버전 관리 도구예요.", "개발을 계속한다면 남겨 두세요."),
            E(4, @"Node\.js", "자바스크립트 실행 환경이에요.", "Claude Code 같은 개발 도구가 쓰고 있다면 남겨 두세요."),
            E(4, @"Python Launcher", "py 명령으로 파이썬을 실행해 주는 도구예요.", "파이썬과 함께 남겨 두세요."),
            E(4, @"^Python \d", "파이썬 실행 환경이에요.", "여러 버전이 설치돼 있으면 쓰지 않는 버전만 지우세요."),
            E(4, @"Anaconda|Miniconda", "데이터 분석용 파이썬 묶음이에요. 용량이 커요.", "쓰지 않으면 지워도 괜찮아요."),
            E(4, @"FFmpeg", "명령어로 동영상을 변환하는 엔진이에요.", "yt-dlp나 whisper 같은 도구가 쓴다면 남겨 두세요."),
            E(4, @"Android Studio|JetBrains|IntelliJ|PyCharm|WebStorm|Rider|CLion", "개발 프로그램(IDE)이에요.", "개발을 계속한다면 남겨 두세요."),

            // 5 · 확인 후 결정
            E(5, @"Locker_gui|AesLocker|EasyCrypt|FocusOnCrypt|VeraCrypt|Folder ?Lock|폴더 ?잠금|AxCrypt|Cryptomator|Wise Folder Hider|Secret Disk|시크릿 ?디스크", "파일이나 폴더를 암호로 잠그는 도구예요.", "⚠ 이 도구로 잠근 파일이 있으면 먼저 잠금을 푼 뒤 지우세요. 그냥 지우면 파일을 못 열 수 있어요."),
            E(5, @"ArtCraft|DeckCraft|GridCraft|PdfCraft", "Learning Machines LLC에서 만든 프로그램이에요. 알려진 정보가 적어요.", "직접 설치해서 쓴다면 남겨 두고, 설치한 기억이 없으면 지우세요."),
            E(5, @"Microsoft Visual C\+\+ 2005", "오래된 C++ 실행 라이브러리예요.", "오래된 프로그램이 쓸 수 있어서 남겨 두는 편이 좋아요."),

            // 9 · 유지
            E(9, @"Microsoft Visual C\+\+", "C++로 만든 게임과 프로그램을 돌리는 실행 라이브러리예요.", "⚠ 지우면 게임이나 프로그램이 켜지지 않을 수 있어요."),
            E(9, @"Microsoft \.NET|Windows Desktop Runtime|\.NET Desktop Runtime|ASP\.NET Core|\.NET Framework|Microsoft Edge WebView2", "여러 프로그램이 함께 쓰는 .NET·웹뷰 실행 환경이에요.", "⚠ 지우면 이 환경을 쓰는 프로그램이 켜지지 않아요."),
            E(9, @"AMD Chipset Software", "메인보드 칩셋 드라이버예요.", "⚠ 지우면 USB나 전원 관리 같은 기능이 느려지거나 불안정해져요."),
            E(9, @"AMD Install Manager", "AMD 드라이버를 설치하고 제거하는 관리 도구예요.", "칩셋 드라이버를 관리할 때 필요해요. 남겨 두세요."),
            E(9, @"AMD Software|Radeon Software|AMD Radeon|AdvancedMicroDevicesInc.*Radeon", "AMD 그래픽 드라이버와 설정 프로그램이에요.", "⚠ 지우면 화면과 게임 성능이 떨어져요."),
            E(9, @"NVIDIA (Graphics Driver|그래픽 드라이버|PhysX|HD Audio|USBC)|NVIDIA Control Panel", "엔비디아 그래픽 드라이버예요.", "⚠ 지우면 화면 성능이 떨어져요."),
            E(9, @"Intel.*(Graphics|Management Engine|Chipset|Wireless|Bluetooth|Rapid Storage|Serial IO)", "인텔 장치 드라이버예요.", "⚠ 지우면 그래픽이나 무선 랜 같은 장치가 제대로 동작하지 않아요."),
            E(9, @"Realtek|Synaptics|ELAN|Dolby|DTS|Waves|Nahimic|Killer|Qualcomm|MediaTek|Broadcom|Thunderbolt", "소리·터치패드·네트워크 같은 장치를 움직이는 드라이버예요.", "⚠ 지우면 그 장치가 제대로 동작하지 않아요."),
            E(9, @"Microsoft (Update Health|Edge$|Edge Update)|Update for Windows|KB\d{6,}|Windows Subsystem|Microsoft Windows Desktop", "윈도우 구성 요소예요.", "⚠ 지우지 마세요. 윈도우 동작에 영향을 줘요."),
            E(9, @"Microsoft (365|Office)|Microsoft\.Office|Hancom|한컴|한글 ?\d|HWP", "업무용 오피스 프로그램이에요.", "업무에 쓰니 남겨 두세요."),
            E(9, @"카카오톡|KakaoTalk|Naver Whale|네이버 웨일|Google Chrome|Mozilla Firefox|Bandizip|반디집|PotPlayer|팟플레이어|7-Zip", "많이 쓰는 일반 프로그램이에요.", "쓴다면 남겨 두세요."),
            E(9, @"깃털|Feather(View|Player|Browser|Calendar|Capture|Find|Zip|Explorer|Launcher|Clean)", "깃털x 프로그램이에요.", "남겨 두세요."),
            E(9, @"Google Drive|OneDrive", "PC 파일을 클라우드 저장 공간과 동기화해 주는 프로그램이에요.", "쓴다면 남겨 두세요."),
            E(9, @"SQL Server.*(CLR Types|Management Objects)|ODBC Driver|OLE DB Driver|Microsoft Access database engine", "다른 프로그램이 데이터베이스에 연결할 때 쓰는 구성 요소예요.", "다른 프로그램이 쓰니 남겨 두세요."),
            E(9, @"Logi Options|Logitech Options|G HUB|Logi Bolt|SetPoint", "로지텍 마우스·키보드의 버튼과 감도를 설정하는 프로그램이에요.", "지우면 직접 정한 버튼 기능을 쓸 수 없어요."),
            E(9, @"원격 데스크톱 연결|Remote Desktop", "윈도우에 기본으로 들어 있는 원격 접속 도구예요.", "남겨 두세요."),
            E(9, @"캡처 도구|ScreenSketch|Snipping|메모장|Notepad|계산기|Calculator|^그림판$|^Microsoft\.Paint$|^사진$|Windows\.Photos|^터미널$|WindowsTerminal|Microsoft Store|WindowsStore|StorePurchase|SecHealthUI|Windows 보안|Windows Security", "윈도우 기본 앱이에요.", "남겨 두세요."),
            E(9, @"Microsoft OneNote|Microsoft\.Office\.OneNote", "MS 필기 앱이에요.", "오피스와 함께 쓴다면 남겨 두세요."),
        };

        // ─────────────────────────── 시작프로그램 ───────────────────────────
        // 1 잔재 삭제 · 2 끄기 권장 · 3 쓰는지에 따라 · 9 유지
        public static readonly List<KbEntry> Startup = new List<KbEntry>
        {
            E(9, @"SecurityHealth|Windows Security notification|Windows 보안 알림", "작업 표시줄 알림 영역에 Windows 보안 아이콘을 보여 줘요.", "꺼도 백신은 그대로 PC를 지켜요. 그래도 켜 두는 편이 좋아요."),
            E(9, @"Fasoo|DRM|Genian|NAC|V3 Internet|AhnLab Policy|SoftCamp.*Document", "회사 보안 프로그램이에요.", "⚠ 끄면 회사 보안 규정에 어긋나요. 끄지 마세요."),
            E(9, @"Logi Options|LogiOptions|Logitech Options|G HUB|LGHUB|SetPoint", "로지텍 마우스·키보드에 내가 정한 버튼과 감도를 적용해 줘요.", "끄면 직접 정한 버튼 기능이 동작하지 않아요."),
            E(9, @"OneDrive", "PC 파일을 OneDrive와 동기화해 줘요.", "끄면 동기화가 멈춰요. 쓴다면 켜 두세요."),
            E(9, @"Synaptics|ELAN|Touchpad|터치패드|Bluetooth|IntelGraphics|igfx|nvcpl|AMD Crash|AMD External|Realtek Audio Manager|RAVCpl|RAVBg", "터치패드·소리·그래픽 같은 장치를 돕는 보조 프로그램이에요.", "끄면 장치 기능 일부가 동작하지 않을 수 있어요."),
            E(9, @"깃털|Feather", "깃털x 프로그램이에요.", "필요해서 켜 둔 것이니 그대로 두세요."),
            E(2, @"nProtect|ASTx|AhnLab Safe|TouchEn|IPinside|Veraport|WIZVERA|Delfino|MagicLine|AnySign|CrossEX|INISAFE|KSign|SecureKeyStroke|UniSign|ePageSAFER", "은행·공공 사이트용 보안 프로그램이에요. 윈도우를 시작할 때 자동으로 실행돼 상주하면서 PC 속도에 영향을 줘요.", "꺼 두세요. 은행이나 공공 사이트에 들어가면 필요할 때 다시 켜져요.", SecurityTag),
            E(2, @"Logi(tech)? Download Assistant|LogiDA", "로지텍 프로그램 설치를 권하는 알림 도구예요.", "꺼 두세요. '설치된 프로그램' 화면에서 지우면 더 깔끔해요."),
            E(2, @"ChatGPT", "AI 비서 앱이에요.", "꺼 두고 필요할 때 켜도 돼요."),
            E(2, @"Steam", "스팀 게임 런처예요. 켤 때마다 업데이트를 확인해서 부팅이 느려질 수 있어요.", "꺼 두고 게임할 때만 켜세요."),
            E(2, @"EpicGamesLauncher|Epic Games", "에픽 게임즈 런처예요.", "꺼 두고 게임할 때만 켜세요."),
            E(2, @"Battle\.net|EADM|EA Desktop|Origin|Ubisoft|Riot|GOG Galaxy", "게임 런처예요.", "꺼 두고 게임할 때만 켜세요."),
            E(2, @"Discord|Spotify|Zoom|Teams|Skype|Telegram|WhatsApp", "메신저·음악 앱이에요. 자동으로 실행되면 백그라운드에 상주하며 메모리를 차지해요.", "꺼 두고 필요할 때 켜도 돼요."),
            E(2, @"ALPDF|알PDF|ALUpdate|ESTsoft|AlYac|알약 업데이트", "이스트소프트 프로그램의 알림·업데이트 도구예요.", "꺼 두세요. 프로그램은 그대로 쓸 수 있어요."),
            E(2, @"AMD Noise Suppression", "AMD 마이크 잡음 제거 기능이에요.", "쓰지 않으면 꺼 두세요."),
            E(2, @"MicrosoftEdgeAutoLaunch|Microsoft Edge", "엣지를 미리 실행해 두는 기능이에요. 엣지를 쓰지 않아도 백그라운드에 상주하며 메모리를 차지해요.", "꺼 두세요. 엣지를 처음 켤 때만 조금 느려져요."),
            E(2, @"PC Manager", "MS PC 정리 도구예요.", "꺼 두세요."),
            E(2, @"^XBOX$|GamingApp|XboxApp", "Xbox 앱이에요.", "꺼 두고 게임할 때만 켜세요."),
            E(2, @"^터미널$|Windows Terminal|WindowsTerminal", "Windows 터미널이에요. 명령어를 입력하는 창이에요.", "꺼 두고 필요할 때 켜세요."),
            E(2, @"Adobe|AdobeGC|CCXProcess|Acrobat|iTunesHelper|jusched|Java Update|QuickTime|Apple Push", "업데이트를 확인하거나 원래 프로그램을 돕는 보조 프로그램이에요. 백그라운드에 늘 상주해요.", "꺼 두세요. 원래 프로그램은 그대로 쓸 수 있어요."),
            E(2, @"ApCent|APP Center|GIGABYTE|AORUS|EasyTune", "기가바이트 메인보드 도구예요.", "꺼 두세요. '설치된 프로그램' 화면에서 지우는 편이 더 좋아요."),
            E(2, @"Google Play Games|GooglePlayGames", "구글 플레이 게임즈예요.", "꺼 두세요."),
            E(2, @"CCleaner|Driver Booster|Advanced SystemCare|IObit|Wise Care|Avast|AVG", "광고를 띄우는 정리·최적화 프로그램이에요. 백그라운드에 늘 상주해요.", "꺼 두세요."),
            E(2, @"GoogleUpdate|Google Update|Update Checker|Updater$|AutoUpdate", "업데이트를 확인하는 도구예요.", "꺼 두세요. 프로그램을 켤 때 스스로 업데이트를 확인해요."),
            E(3, @"Google ?Drive|GoogleDriveFS", "PC 파일을 구글 드라이브와 동기화해 줘요.", "동기화를 쓴다면 켜 두고, 쓰지 않으면 꺼도 돼요."),
            E(3, @"KakaoTalk|카카오톡", "카카오톡 메신저예요.", "PC를 켜자마자 메시지를 받으려면 켜 두세요."),
            E(3, @"Internet Download Manager|IDMan", "다운로드 속도를 높여 주는 프로그램이에요.", "브라우저 다운로드를 빠르게 받고 싶다면 켜 두세요."),
            E(3, @"모바일 장치|Mobile devices|CrossDevice|Phone Link|YourPhone|휴대폰과 연결", "휴대폰과 PC를 연결해 줘요.", "휴대폰 연결을 쓰지 않으면 꺼도 돼요."),
            E(3, @"Radeon Software|AMD Software|RadeonSoftware|cncmd", "AMD 그래픽 설정 앱이에요. 단축키와 게임 화면 위 정보 창을 맡아요.", "꺼도 드라이버는 그대로 동작해요. 게임 화면 위 정보 창을 쓰지 않으면 꺼도 돼요."),
            E(3, @"Realtek HD Audio Universal Service|RtkAudUService", "Realtek 소리 보조 서비스예요.", "꺼도 소리는 잘 나요. 이어폰을 꽂을 때 뜨는 알림 정도만 사라져요."),
            E(3, @"Claude", "AI 비서 앱이에요.", "필요할 때 켜도 돼요."),
            E(3, @"Locker_gui|AesLocker", "폴더 잠금 프로그램이에요.", "자동 잠금을 쓴다면 켜 두세요."),
            E(3, @"Unicorn|유니콘", "HTTPS 차단을 우회하는 프로그램이에요.", "우회가 필요할 때만 켜세요."),
            E(3, @"NAVER MYBOX|MYBOX|Dropbox|iCloud", "PC 파일을 클라우드 저장 공간과 동기화해 주는 프로그램이에요.", "동기화를 쓴다면 켜 두세요."),
            E(3, @"Bandizip|PotPlayer|Daum|Naver|Whale|웨일", "자주 쓰는 프로그램의 보조 기능이에요.", "꺼도 프로그램은 그대로 쓸 수 있어요."),
        };

        // ─────────────────────────── 자동 시작 서비스(타사) ───────────────────────────
        public static readonly List<KbEntry> Services = new List<KbEntry>
        {
            E(9, @"Fasoo|DRM|Genian|NAC|V3|AhnLab Policy|SoftCamp.*Document|VPN|AnyConnect|Forti", "회사 보안 서비스예요.", "⚠ 그대로 두세요. 임의로 끄면 회사 보안 규정에 어긋나요."),
            E(9, @"Defender|Security Center|Sentinel|Kaspersky|McAfee|Norton|Avast|ESET|Sophos", "백신·보안 서비스예요.", "⚠ 그대로 두세요. 끄면 PC가 위험해질 수 있어요."),
            E(2, @"nProtect|ASTx|AhnLab Safe|TouchEn|IPinside|Veraport|WIZVERA|Delfino|MagicLine|AnySign|CrossEX|INISAFE|KSign|SecureKeyStroke|UniSign", "은행·공공 사이트용 보안 프로그램의 서비스예요. 윈도우를 시작할 때 자동으로 실행돼 상주하면서 PC 속도에 영향을 줘요.", "'수동'으로 바꿔 두세요. 사이트에 들어가면 필요할 때 다시 켜져요.", SecurityTag),
            E(2, @"Google Play Games|GooglePlayGames|GPG", "구글 플레이 게임즈 서비스예요.", "앱을 쓰지 않으면 '수동'으로 바꿔도 돼요. 앱을 지우면 함께 없어져요."),
            E(2, @"PC Manager|PCManager", "MS PC Manager 서비스예요.", "'수동'으로 바꿔도 돼요. 앱을 지우면 함께 없어져요."),
            E(2, @"GIGABYTE|Gigabyte|EasyTune|AppCenter|gdrv|AORUS|GCC", "기가바이트 메인보드 도구의 서비스예요.", "APP Center를 지우면 함께 없어져요."),
            E(2, @"TeamViewer|AnyDesk|RustDesk", "원격 조종 프로그램의 서비스예요.", "쓰지 않으면 보안을 위해 '수동'으로 바꾸세요."),
            E(2, @"Bonjour", "같은 네트워크의 애플 기기를 찾는 서비스예요.", "애플 프로그램을 쓰지 않으면 '수동'으로 바꿔도 돼요."),
            E(2, @"CCleaner|IObit|Driver Booster|Advanced SystemCare", "광고를 띄우는 정리 프로그램의 서비스예요.", "'수동'으로 바꿔 두세요."),
            E(3, @"Adobe|AGS|AGMService", "어도비 프로그램을 돕는 서비스예요.", "어도비 프로그램을 쓰지 않으면 '수동'으로 바꿔도 돼요."),
            E(3, @"Steam Client Service", "스팀 보조 서비스예요.", "평소에는 꺼져 있다가 필요할 때만 켜져요. 그대로 둬도 돼요."),
            E(3, @"Logi|Logitech", "로지텍 보조 서비스예요.", "장치 설정 프로그램을 쓰지 않으면 '수동'으로 바꿔도 돼요."),
            E(3, @"Epic Online Services|EpicOnlineServices", "에픽 게임 보조 서비스예요.", "게임을 켤 때 저절로 켜져요. '수동'으로 바꿔도 돼요."),
            E(3, @"Google Update|GoogleUpdater|gupdate|Edge Update|edgeupdate|MicrosoftEdgeElevationService|Mozilla Maintenance", "브라우저를 자동으로 업데이트하는 서비스예요.", "그대로 두세요. 보안 업데이트를 받는 데 필요해요."),
            E(9, @"AMD|Radeon|ATI External|NVIDIA|Intel|Realtek|Synaptics|Dolby|DTS|Waves|Nahimic|Bluetooth|Killer|Qualcomm|MediaTek", "장치 드라이버 서비스예요.", "⚠ 그대로 두세요. 장치가 동작하는 데 필요해요."),
            E(9, @"Office|ClickToRun|Hancom|한컴|OneDrive|Google Drive|GoogleDriveFS", "업무 프로그램 서비스예요.", "그대로 두세요."),
            E(9, @"VMware|VirtualBox|Hyper-V|Docker|WSL", "가상 PC를 돌리는 서비스예요.", "가상 PC를 쓴다면 그대로 두세요."),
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
                case 1: return "바로 지워도 됨";
                case 2: return "지우기 권장";
                case 3: return "안 쓰면 지우기";
                case 4: return "개발 도구";
                case 5: return "확인 후 결정";
                case 9: return "남겨 두기";
                default: return "확인 필요";
            }
        }

        public static string AppPriorityHelp(int p)
        {
            switch (p)
            {
                case 1: return "없어도 PC 동작에 영향을 주지 않아요. 바로 지워도 돼요.";
                case 2: return "백그라운드에 늘 상주하거나 다른 프로그램과 하는 일이 겹쳐요. 지우는 편이 좋아요.";
                case 3: return "쓰지 않는다면 지워도 돼요.";
                case 4: return "개발할 때 쓰는 도구예요. 개발을 하지 않으면 지워도 돼요.";
                case 5: return "지우기 전에 한 번 확인해 보세요.";
                case 9: return "지우면 다른 프로그램이나 장치가 제대로 동작하지 않을 수 있어요.";
                default: return "판단 규칙에 없는 프로그램이에요. 웹 검색으로 확인해 보세요.";
            }
        }

        public static string StartupPriorityHelp(int p)
        {
            switch (p)
            {
                case 1: return "프로그램은 이미 지워졌는데 목록에 항목만 남았어요. 지워도 돼요.";
                case 2: return "부팅할 때 자동으로 실행될 필요가 없어요. 꺼도 프로그램은 그대로 쓸 수 있어요.";
                case 3: return "쓰는지에 따라 켜 두거나 꺼요.";
                case 9: return "켜 두는 편이 좋아요.";
                default: return "판단 규칙에 없는 항목이에요. 웹 검색으로 확인해 보세요.";
            }
        }

        public static string StartupPriorityLabel(int p)
        {
            switch (p)
            {
                case 1: return "남은 항목";
                case 2: return "꺼도 됨";
                case 3: return "쓰면 켜 두기";
                case 9: return "켜 두기";
                default: return "확인 필요";
            }
        }
    }
}
