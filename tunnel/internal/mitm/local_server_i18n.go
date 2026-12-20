package mitm

import (
	"net/http"
	"os"
	"path/filepath"
	"strings"
	"sync"
)

const AppLanguageFile = "app_language.txt"

// Official Sift app logo (embedded PNG from the Android launcher icon).
const blockAdsLogoSVG = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 128 128" width="100%" height="100%">
  <image width="128" height="128" href="data:image/png;base64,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"/>
</svg>`

type localPageStrings struct {
	Lang        string
	Dir         string
	BadgeActive string
	Subtitle    string
	Description string
	DownloadBtn string
	GuideTitle  string
	Step1       string
	Step2       string
	FooterNote  string
}

var (
	localLangMu sync.RWMutex
	localLang   string
)

// SetLocalAssetLanguage sets the preferred UI language for local.pwhs.app.
// Empty string or "system" falls back to the language file in certDir or English ("en").
func SetLocalAssetLanguage(lang string) {
	localLangMu.Lock()
	localLang = strings.TrimSpace(lang)
	localLangMu.Unlock()
}

func resolveLocalAssetLang(req *http.Request) string {
	if req != nil && req.URL != nil {
		if q := strings.TrimSpace(req.URL.Query().Get("lang")); q != "" {
			return normalizeLangCode(q)
		}
	}

	localLangMu.RLock()
	lang := localLang
	localLangMu.RUnlock()

	if lang == "" || strings.EqualFold(lang, "system") {
		certMu.RLock()
		cm := certManagerInstance
		certMu.RUnlock()
		if cm != nil && cm.certDir != "" {
			if data, err := os.ReadFile(filepath.Join(cm.certDir, AppLanguageFile)); err == nil {
				fileLang := strings.TrimSpace(string(data))
				if fileLang != "" && !strings.EqualFold(fileLang, "system") {
					lang = fileLang
				}
			}
		}
	}

	return normalizeLangCode(lang)
}

func normalizeLangCode(raw string) string {
	code := strings.ToLower(strings.TrimSpace(raw))
	if code == "" || code == "system" {
		return "en"
	}
	code = strings.ReplaceAll(code, "_", "-")
	switch {
	case strings.HasPrefix(code, "vi"):
		return "vi"
	case strings.HasPrefix(code, "ja"):
		return "ja"
	case strings.HasPrefix(code, "ko"):
		return "ko"
	case strings.HasPrefix(code, "zh"):
		return "zh"
	case strings.HasPrefix(code, "th"):
		return "th"
	case strings.HasPrefix(code, "es"):
		return "es"
	case strings.HasPrefix(code, "ru"):
		return "ru"
	case strings.HasPrefix(code, "it"):
		return "it"
	case strings.HasPrefix(code, "ar"):
		return "ar"
	case strings.HasPrefix(code, "tr"):
		return "tr"
	case strings.HasPrefix(code, "pl"):
		return "pl"
	case strings.HasPrefix(code, "in"), strings.HasPrefix(code, "id"):
		return "id"
	case strings.HasPrefix(code, "pt"):
		return "pt"
	case strings.HasPrefix(code, "uk"):
		return "uk"
	case strings.HasPrefix(code, "de"):
		return "de"
	case strings.HasPrefix(code, "cs"):
		return "cs"
	case strings.HasPrefix(code, "iw"), strings.HasPrefix(code, "he"):
		return "he"
	case strings.HasPrefix(code, "fr"):
		return "fr"
	case strings.HasPrefix(code, "kk"):
		return "kk"
	default:
		return "en"
	}
}

var localTranslations = map[string]localPageStrings{
	"en": {
		Lang:        "en",
		Dir:         "ltr",
		BadgeActive: "Active Protection",
		Subtitle:    "Official On-Device HTTPS & DNS Shield",
		Description: "HTTPS Filtering & DNS Shield are running locally on your device. 100% of traffic is filtered on-device with zero telemetry and no external servers.",
		DownloadBtn: "Download Root CA Certificate (Sift-CA.crt)",
		GuideTitle:  "Installation Guide:",
		Step1:       "1. Download the Root CA certificate to your device.",
		Step2:       "2. Open Settings → Security & privacy → More security settings → Encryption & credentials → Install a certificate → CA certificate.",
		FooterNote:  "100% On-Device • Zero Telemetry • Open Source",
	},
	"vi": {
		Lang:        "vi",
		Dir:         "ltr",
		BadgeActive: "Đang hoạt động",
		Subtitle:    "Bộ lọc HTTPS & DNS cục bộ chính thức",
		Description: "HTTPS Filtering & DNS Shield đang chạy cục bộ trên thiết bị của bạn. 100% dữ liệu được lọc nội bộ trên máy, không telemetry, không gửi dữ liệu ra máy chủ bên ngoài.",
		DownloadBtn: "Tải Chứng Chỉ Root CA (Sift-CA.crt)",
		GuideTitle:  "Hướng dẫn cài đặt:",
		Step1:       "1. Tải chứng chỉ Root CA về thiết bị.",
		Step2:       "2. Vào Cài đặt → Bảo mật & quyền riêng tư → Thông tin xác thực → Cài đặt chứng chỉ → Chứng chỉ CA.",
		FooterNote:  "100% Trên thiết bị • Không Telemetry • Mã nguồn mở",
	},
	"ja": {
		Lang:        "ja",
		Dir:         "ltr",
		BadgeActive: "保護有効",
		Subtitle:    "公式オンデバイス HTTPS & DNS シールド",
		Description: "HTTPS フィルタリングと DNS シールドはデバイス上でローカルに動作しています。通信は 100% 端末内で処理され、外部へのデータ送信はありません。",
		DownloadBtn: "ルート CA 証明書をダウンロード (Sift-CA.crt)",
		GuideTitle:  "インストール手順:",
		Step1:       "1. 証明書ファイルをデバイスにダウンロードします。",
		Step2:       "2. 設定 → セキュリティとプライバシー → 暗号化と認証情報 → 証明書のインストール → CA 証明書 を開きます。",
		FooterNote:  "100% オンデバイス • テレメトリなし • オープンソース",
	},
	"ko": {
		Lang:        "ko",
		Dir:         "ltr",
		BadgeActive: "보호 활성화됨",
		Subtitle:    "공식 온디바이스 HTTPS & DNS 보호",
		Description: "HTTPS 필터링 및 DNS 보호가 기기 내부에서 로컬로 실행 중입니다. 모든 트래픽은 100% 기기 내에서 처리되며 외부로 전송되지 않습니다.",
		DownloadBtn: "루트 CA 인증서 다운로드 (Sift-CA.crt)",
		GuideTitle:  "설치 안내:",
		Step1:       "1. 루트 CA 인증서를 기기에 다운로드합니다.",
		Step2:       "2. 설정 → 보안 및 개인정보 보호 → 기타 보안 설정 → 저장공간에서 인증서 설치 → CA 인증서로 이동합니다.",
		FooterNote:  "100% 온디바이스 • 텔레메트리 없음 • 오픈소스",
	},
	"zh": {
		Lang:        "zh",
		Dir:         "ltr",
		BadgeActive: "保护运行中",
		Subtitle:    "官方本地 HTTPS 与 DNS 防护引擎",
		Description: "HTTPS 过滤与 DNS 防护正在您的设备本地运行。100% 流量在设备端过滤，零遥测，不向任何外部服务器发送数据。",
		DownloadBtn: "下载根证书 (Sift-CA.crt)",
		GuideTitle:  "安装说明：",
		Step1:       "1. 将根证书下载到您的设备。",
		Step2:       "2. 前往 设置 → 安全与隐私 → 更多安全设置 → 加密与凭据 → 安装证书 → CA 证书。",
		FooterNote:  "100% 本地处理 • 零遥测 • 开源透明",
	},
	"th": {
		Lang:        "th",
		Dir:         "ltr",
		BadgeActive: "ทำงานอยู่",
		Subtitle:    "ระบบป้องกัน HTTPS & DNS บนอุปกรณ์อย่างเป็นทางการ",
		Description: "การกรอง HTTPS และ DNS Shield กำลังทำงานภายในเครื่องของคุณ กรองข้อมูล 100% บนอุปกรณ์โดยไม่ส่งข้อมูลออกภายนอก",
		DownloadBtn: "ดาวน์โหลดใบรับรอง Root CA (Sift-CA.crt)",
		GuideTitle:  "วิธีติดตั้ง:",
		Step1:       "1. ดาวน์โหลดใบรับรองลงในเครื่อง",
		Step2:       "2. ไปที่ การตั้งค่า → ความปลอดภัยและความเป็นส่วนตัว → การตั้งค่าความปลอดภัยเพิ่มเติม → ติดตั้งใบรับรอง → ใบรับรอง CA",
		FooterNote:  "100% บนอุปกรณ์ • ไม่มีการเก็บข้อมูล • โอเพนซอร์ส",
	},
	"es": {
		Lang:        "es",
		Dir:         "ltr",
		BadgeActive: "Protección activa",
		Subtitle:    "Escudo oficial local de HTTPS y DNS",
		Description: "El filtrado HTTPS y el escudo DNS se ejecutan localmente en tu dispositivo. El 100% del tráfico se filtra en el dispositivo sin telemetría.",
		DownloadBtn: "Descargar certificado Root CA (Sift-CA.crt)",
		GuideTitle:  "Guía de instalación:",
		Step1:       "1. Descarga el certificado Root CA en tu dispositivo.",
		Step2:       "2. Ve a Ajustes → Seguridad y privacidad → Cifrado y credenciales → Instalar un certificado → Certificado CA.",
		FooterNote:  "100% En el dispositivo • Cero telemetría • Código abierto",
	},
	"ru": {
		Lang:        "ru",
		Dir:         "ltr",
		BadgeActive: "Защита активна",
		Subtitle:    "Официальный локальный HTTPS и DNS экран",
		Description: "HTTPS-фильтрация и DNS-защита работают локально на вашем устройстве. 100% трафика фильтруется без телеметрии и внешних серверов.",
		DownloadBtn: "Скачать корневой сертификат CA (Sift-CA.crt)",
		GuideTitle:  "Инструкция по установке:",
		Step1:       "1. Скачайте сертификат Root CA на устройство.",
		Step2:       "2. Откройте Настройки → Безопасность → Шифрование и учетные данные → Установка сертификата → Сертификат ЦС.",
		FooterNote:  "100% На устройстве • Без телеметрии • Открытый код",
	},
	"it": {
		Lang:        "it",
		Dir:         "ltr",
		BadgeActive: "Protezione attiva",
		Subtitle:    "Scudo HTTPS & DNS locale ufficiale",
		Description: "Il filtro HTTPS e lo scudo DNS sono attivi localmente sul dispositivo. Il 100% del traffico è filtrato sul dispositivo senza telemetria.",
		DownloadBtn: "Scarica certificato Root CA (Sift-CA.crt)",
		GuideTitle:  "Guida all'installazione:",
		Step1:       "1. Scarica il certificato Root CA sul dispositivo.",
		Step2:       "2. Vai in Impostazioni → Sicurezza e privacy → Crittografia e credenziali → Installa un certificato → Certificato CA.",
		FooterNote:  "100% Sul dispositivo • Zero telemetria • Open Source",
	},
	"ar": {
		Lang:        "ar",
		Dir:         "rtl",
		BadgeActive: "الحماية نشطة",
		Subtitle:    "درع HTTPS و DNS المحلي الرسمي",
		Description: "تعمل تصفية HTTPS ودرع DNS محلياً على جهازك. تتم تصفية 100% من البيانات داخل الجهاز بدون أي تتبع أو خوادم خارجية.",
		DownloadBtn: "تنزيل شهادة الجذر (Sift-CA.crt)",
		GuideTitle:  "دليل التثبيت:",
		Step1:       "1. قم بتنزيل شهادة Root CA على جهازك.",
		Step2:       "2. انتقل إلى الإعدادات ← الأمان والخصوصية ← التشفير وبيانات الاعتماد ← تثبيت شهادة ← شهادة CA.",
		FooterNote:  "100% على الجهاز • بدون تتبع • مفتوح المصدر",
	},
	"tr": {
		Lang:        "tr",
		Dir:         "ltr",
		BadgeActive: "Koruma Aktif",
		Subtitle:    "Resmi Cihaz İçi HTTPS ve DNS Kalkanı",
		Description: "HTTPS Filtreleme ve DNS Kalkanı cihazınızda yerel olarak çalışıyor. Verilerin %100'ü telemetri olmadan cihaz içinde filtrelenir.",
		DownloadBtn: "Kök CA Sertifikasını İndir (Sift-CA.crt)",
		GuideTitle:  "Kurulum Rehberi:",
		Step1:       "1. Kök CA sertifikasını cihazınıza indirin.",
		Step2:       "2. Ayarlar → Güvenlik ve gizlilik → Şifreleme ve kimlik bilgileri → Sertifika yükle → CA sertifikası yolunu izleyin.",
		FooterNote:  "%100 Cihaz İçi • Sıfır Telemetri • Açık Kaynak",
	},
	"pl": {
		Lang:        "pl",
		Dir:         "ltr",
		BadgeActive: "Ochrona aktywna",
		Subtitle:    "Oficjalna lokalna tarcza HTTPS i DNS",
		Description: "Filtrowanie HTTPS i tarcza DNS działają lokalnie na urządzeniu. 100% ruchu jest filtrowane na urządzeniu bez telemetrii.",
		DownloadBtn: "Pobierz certyfikat Root CA (Sift-CA.crt)",
		GuideTitle:  "Instrukcja instalacji:",
		Step1:       "1. Pobierz certyfikat Root CA na urządzenie.",
		Step2:       "2. Otwórz Ustawienia → Bezpieczeństwo i prywatność → Szyfrowanie i dane logowania → Zainstaluj certyfikat → Certyfikat CA.",
		FooterNote:  "100% Na urządzeniu • Zero telemetrii • Open Source",
	},
	"id": {
		Lang:        "id",
		Dir:         "ltr",
		BadgeActive: "Perlindungan Aktif",
		Subtitle:    "Perisai HTTPS & DNS Lokal Resmi",
		Description: "Pemfilteran HTTPS & Perisai DNS berjalan secara lokal di perangkat Anda. 100% lalu lintas difilter di perangkat tanpa telemetri.",
		DownloadBtn: "Unduh Sertifikat Root CA (Sift-CA.crt)",
		GuideTitle:  "Panduan Instalasi:",
		Step1:       "1. Unduh sertifikat Root CA ke perangkat Anda.",
		Step2:       "2. Buka Pengaturan → Keamanan & privasi → Enkripsi & kredensial → Instal sertifikat → Sertifikat CA.",
		FooterNote:  "100% Di Perangkat • Tanpa Telemetri • Sumber Terbuka",
	},
	"pt": {
		Lang:        "pt",
		Dir:         "ltr",
		BadgeActive: "Proteção Ativa",
		Subtitle:    "Escudo Oficial Local de HTTPS e DNS",
		Description: "A filtragem HTTPS e o escudo DNS estão rodando localmente no seu dispositivo. 100% do tráfego é filtrado no aparelho sem telemetria.",
		DownloadBtn: "Baixar Certificado Root CA (Sift-CA.crt)",
		GuideTitle:  "Guia de Instalação:",
		Step1:       "1. Baixe o certificado Root CA no seu dispositivo.",
		Step2:       "2. Acesse Configurações → Segurança e privacidade → Criptografia e credenciais → Instalar um certificado → Certificado CA.",
		FooterNote:  "100% No Dispositivo • Zero Telemetria • Código Aberto",
	},
	"uk": {
		Lang:        "uk",
		Dir:         "ltr",
		BadgeActive: "Захист активний",
		Subtitle:    "Офіційний локальний HTTPS та DNS щит",
		Description: "Фільтрація HTTPS та DNS-захист працюють локально на вашому пристрої. 100% трафіку фільтрується без телеметрії.",
		DownloadBtn: "Завантажити сертифікат Root CA (Sift-CA.crt)",
		GuideTitle:  "Інструкція зі встановлення:",
		Step1:       "1. Завантажте сертифікат Root CA на пристрій.",
		Step2:       "2. Відкрийте Налаштування → Безпека та конфіденційність → Шифрування та облікові дані → Встановити сертифікат → Сертифікат ЦС.",
		FooterNote:  "100% На пристрої • Без телеметрії • Відкритий код",
	},
	"de": {
		Lang:        "de",
		Dir:         "ltr",
		BadgeActive: "Schutz aktiv",
		Subtitle:    "Offizieller lokaler HTTPS- & DNS-Schutzschild",
		Description: "HTTPS-Filterung & DNS-Schutz laufen lokal auf Ihrem Gerät. 100% des Datenverkehrs wird auf dem Gerät ohne Telemetrie gefiltert.",
		DownloadBtn: "Root-CA-Zertifikat herunterladen (Sift-CA.crt)",
		GuideTitle:  "Installationsanleitung:",
		Step1:       "1. Laden Sie das Root-CA-Zertifikat auf Ihr Gerät herunter.",
		Step2:       "2. Öffnen Sie Einstellungen → Sicherheit & Datenschutz → Verschlüsselung & Anmeldedaten → Zertifikat installieren → CA-Zertifikat.",
		FooterNote:  "100% Auf dem Gerät • Keine Telemetrie • Open Source",
	},
	"cs": {
		Lang:        "cs",
		Dir:         "ltr",
		BadgeActive: "Ochrana aktivní",
		Subtitle:    "Oficiální lokální štít HTTPS a DNS",
		Description: "Filtrování HTTPS a štít DNS běží lokálně ve vašem zařízení. 100 % provozu je filtrováno přímo v zařízení bez telemetrie.",
		DownloadBtn: "Stáhnout certifikát Root CA (Sift-CA.crt)",
		GuideTitle:  "Návod k instalaci:",
		Step1:       "1. Stáhněte si certifikát Root CA do zařízení.",
		Step2:       "2. Přejděte do Nastavení → Zabezpečení a soukromí → Šifrování a přihlašovací údaje → Nainstalovat certifikát → Certifikát CA.",
		FooterNote:  "100% V zařízení • Nulová telemetrie • Open Source",
	},
	"he": {
		Lang:        "he",
		Dir:         "rtl",
		BadgeActive: "הגנה פעילה",
		Subtitle:    "מגן HTTPS ו-DNS מקומי רשמי",
		Description: "סינון HTTPS ומגן DNS פועלים באופן מקומי במכשיר שלך. 100% מהתעבורה מסוננת על המכשיר ללא טלמטריה.",
		DownloadBtn: "הורד תעודת שורש (Sift-CA.crt)",
		GuideTitle:  "מדריך התקנה:",
		Step1:       "1. הורד את תעודת ה-Root CA למכשיר שלך.",
		Step2:       "2. עבור אל הגדרות ← אבטחה ופרטיות ← הצפנה ואישורים ← התקנת אישור ← אישור CA.",
		FooterNote:  "100% על המכשיר • אפס טלמטריה • קוד פתוח",
	},
	"fr": {
		Lang:        "fr",
		Dir:         "ltr",
		BadgeActive: "Protection active",
		Subtitle:    "Bouclier HTTPS & DNS local officiel",
		Description: "Le filtrage HTTPS et le bouclier DNS fonctionnent localement sur votre appareil. 100 % du trafic est filtré sur l'appareil sans télémétrie.",
		DownloadBtn: "Télécharger le certificat Root CA (Sift-CA.crt)",
		GuideTitle:  "Guide d'installation :",
		Step1:       "1. Téléchargez le certificat Root CA sur votre appareil.",
		Step2:       "2. Allez dans Paramètres → Sécurité et confidentialité → Chiffrement et identifiants → Installer un certificat → Certificat CA.",
		FooterNote:  "100 % Sur l'appareil • Zéro télémétrie • Open Source",
	},
	"kk": {
		Lang:        "kk",
		Dir:         "ltr",
		BadgeActive: "Қорғаныс белсенді",
		Subtitle:    "Ресми жергілікті HTTPS және DNS қалқаны",
		Description: "HTTPS сүзгілеу және DNS қалқаны құрылғыңызда жергілікті түрде жұмыс істейді. Трафиктің 100%-ы телеметриясыз сүзіледі.",
		DownloadBtn: "Root CA сертификатын жүктеу (Sift-CA.crt)",
		GuideTitle:  "Орнату нұсқаулығы:",
		Step1:       "1. Root CA сертификатын құрылғыға жүктеپ алыңыз.",
		Step2:       "2. Баптаулар → Қауіпсіздік және құпиялылық → Шифрлау және тіркелгі деректері → Сертификат орнату → CA сертификаты тармағына өтіңіз.",
		FooterNote:  "100% Құрылғыда • Телеметрия жоқ • Ашық бастапқы код",
	},
}
