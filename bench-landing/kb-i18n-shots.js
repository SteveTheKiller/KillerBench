// The captions of the report screenshots on the KillerBench front page, in every language. The English text is in index.html.
(function () {
  var keys = ["shot_updates", "shot_print", "shot_services", "shot_security", "shot_newpc", "shot_encryption", "shot_apps", "shot_devices", "shot_privacy"];
  var texts = {
  "ar": [
    "Windows Update، ثيم أسود مع اللون المميز الأحمر - صف لكل فحص",
    "الطباعة، ثيم 98SE - فحوص قائمة انتظار الطباعة والمنفذ وخدمة التخزين المؤقت",
    "خدمات Windows الأساسية بعد الإصلاح، ثيم داكن مع اللون المميز الأخضر - بتكبير التطبيق 110%",
    "Microsoft Defender، ثيم أسود مع اللون المميز الأرجواني - صفحة الأداة مع إخفاء المخرجات",
    "التهيئة، ثيم الهذيان - مجموعات التطبيقات والإعدادات لكمبيوتر جديد",
    "BitLocker، ثيم داكن مع اللون المميز البرتقالي - الحماية وواقيات المفاتيح ونسخ مفتاح الاسترداد احتياطيًا",
    "التطبيقات المثبتة، ثيم أسود مع اللون المميز الأخضر - بتكبير التطبيق 125%",
    "مشكلات الأجهزة، ثيم داكن مع اللون المميز الأرجواني الفاتح - الأجهزة التي تعرض رمز مشكلة",
    "الخصوصية، ثيم أسود مع اللون المميز الأصفر - الإعدادات وأذونات التطبيقات"
  ],
  "bn": [
    "Windows Update, লাল অ্যাকসেন্টসহ কালো থিম - প্রতিটি পরীক্ষার জন্য একটি সারি",
    "প্রিন্টিং, 98SE থিম - প্রিন্ট কিউ, পোর্ট ও স্পুলার পরীক্ষা",
    "মেরামতের পর মূল Windows সার্ভিস, সবুজ অ্যাকসেন্টসহ গাঢ় থিম - অ্যাপ জুম 110%",
    "Microsoft Defender, বেগুনি অ্যাকসেন্টসহ কালো থিম - আউটপুট লুকানো অবস্থায় টুলের পাতা",
    "মেশিন প্রস্তুতি, প্রলাপ থিম - নতুন কম্পিউটারের জন্য অ্যাপ ও কনফিগারেশন গ্রুপ",
    "BitLocker, কমলা অ্যাকসেন্টসহ গাঢ় থিম - সুরক্ষা, কী প্রোটেক্টর ও রিকভারি কী ব্যাকআপ",
    "ইনস্টল করা অ্যাপ, সবুজ অ্যাকসেন্টসহ কালো থিম - অ্যাপ জুম 125%",
    "ডিভাইস সমস্যা, ম্যাজেন্টা অ্যাকসেন্টসহ গাঢ় থিম - যেসব ডিভাইসে সমস্যা কোড আছে",
    "গোপনীয়তা, হলুদ অ্যাকসেন্টসহ কালো থিম - সেটিংস ও অ্যাপের অনুমতি"
  ],
  "cs": [
    "Windows Update, motiv Černý s červeným zvýrazněním - jeden řádek pro každou kontrolu",
    "Tisk, motiv 98SE - kontroly tiskové fronty, portu a zařazování tisku",
    "Základní služby Windows po opravě, motiv Tmavý se zeleným zvýrazněním - při přiblížení aplikace 110 %",
    "Microsoft Defender, motiv Černý s fialovým zvýrazněním - stránka nástroje se skrytým výstupem",
    "Zprovoznění, motiv Delirium - skupiny aplikací a konfigurace pro nový počítač",
    "BitLocker, motiv Tmavý s oranžovým zvýrazněním - ochrana, ochrany klíče a záloha klíče pro obnovení",
    "Nainstalované aplikace, motiv Černý se zeleným zvýrazněním - při přiblížení aplikace 125 %",
    "Problémy se zařízeními, motiv Tmavý s purpurovým zvýrazněním - zařízení s kódem problému",
    "Soukromí, motiv Černý se žlutým zvýrazněním - nastavení a oprávnění aplikací"
  ],
  "de": [
    "Windows Update, Design Schwarz mit rotem Akzent - eine Zeile für jede Prüfung",
    "Drucken, Design 98SE - Prüfungen für Druckwarteschlange, Anschluss und Spooler",
    "Windows-Kerndienste nach einer Reparatur, Design Dunkel mit grünem Akzent - bei 110 % App-Zoom",
    "Microsoft Defender, Design Schwarz mit violettem Akzent - die Werkzeugseite mit ausgeblendeter Ausgabe",
    "Einrichtung, Design Delirium - Anwendungs- und Konfigurationsgruppen für einen neuen Computer",
    "BitLocker, Design Dunkel mit orangefarbenem Akzent - Schutz, Schlüsselschutzvorrichtungen und Sicherung des Wiederherstellungsschlüssels",
    "Installierte Anwendungen, Design Schwarz mit grünem Akzent - bei 125 % App-Zoom",
    "Geräteprobleme, Design Dunkel mit magentafarbenem Akzent - Geräte mit einem Problemcode",
    "Datenschutz, Design Schwarz mit gelbem Akzent - Einstellungen und App-Berechtigungen"
  ],
  "es": [
    "Windows Update, tema Negro con acento rojo - una fila para cada comprobación",
    "Impresión, tema 98SE - comprobaciones de la cola, el puerto y el administrador de trabajos de impresión",
    "Servicios principales de Windows tras una reparación, tema Oscuro con acento verde - con zoom de la aplicación al 110 %",
    "Microsoft Defender, tema Negro con acento morado - la página de la herramienta con la salida oculta",
    "Puesta en marcha, tema Delirio - grupos de aplicaciones y configuración para un equipo nuevo",
    "BitLocker, tema Oscuro con acento naranja - protección, protectores de clave y copia de seguridad de la clave de recuperación",
    "Aplicaciones instaladas, tema Negro con acento verde - con zoom de la aplicación al 125 %",
    "Problemas de dispositivos, tema Oscuro con acento magenta - dispositivos con un código de problema",
    "Privacidad, tema Negro con acento amarillo - ajustes y permisos de las aplicaciones"
  ],
  "fa": [
    "Windows Update، تم Black با رنگ تأکید قرمز - یک ردیف برای هر بررسی",
    "چاپ، تم 98SE - بررسی‌های صف چاپ، درگاه و اسپولر",
    "سرویس‌های اصلی Windows پس از تعمیر، تم Dark با رنگ تأکید سبز - با بزرگ‌نمایی 110% برنامه",
    "Microsoft Defender، تم Black با رنگ تأکید بنفش - صفحه ابزار با خروجی پنهان",
    "راه‌اندازی اولیه، تم Delirium - گروه‌های برنامه و پیکربندی برای یک رایانه جدید",
    "BitLocker، تم Dark با رنگ تأکید نارنجی - حفاظت، محافظ‌های کلید و پشتیبان‌گیری کلید بازیابی",
    "برنامه‌های نصب‌شده، تم Black با رنگ تأکید سبز - با بزرگ‌نمایی 125% برنامه",
    "مشکلات دستگاه، تم Dark با رنگ تأکید سرخابی - دستگاه‌هایی که کد مشکل دارند",
    "حریم خصوصی، تم Black با رنگ تأکید زرد - تنظیمات و مجوزهای برنامه‌ها"
  ],
  "fr": [
    "Windows Update, thème Noir avec l'accentuation rouge - une ligne pour chaque vérification",
    "Impression, thème 98SE - vérifications de la file d'attente, du port et du spouleur",
    "Services Windows essentiels après une réparation, thème Sombre avec l'accentuation verte - avec un zoom de 110 %",
    "Microsoft Defender, thème Noir avec l'accentuation violette - la page de l'outil avec la sortie masquée",
    "Mise en service, thème Délire - groupes d'applications et de configuration pour un nouvel ordinateur",
    "BitLocker, thème Sombre avec l'accentuation orange - protection, protecteurs de clé et sauvegarde de la clé de récupération",
    "Applications installées, thème Noir avec l'accentuation verte - avec un zoom de 125 %",
    "Problèmes de périphériques, thème Sombre avec l'accentuation magenta - périphériques signalant un code de problème",
    "Confidentialité, thème Noir avec l'accentuation jaune - paramètres et autorisations des applications"
  ],
  "he": [
    "Windows Update, ערכת נושא שחורה עם הדגשה אדומה - שורה לכל בדיקה",
    "הדפסה, ערכת נושא 98SE - בדיקות תור ההדפסה, היציאה ושירות ההדפסה ברקע",
    "שירותי הליבה של Windows לאחר תיקון, ערכת נושא כהה עם הדגשה ירוקה - בהגדלת יישום של 110%",
    "Microsoft Defender, ערכת נושא שחורה עם הדגשה סגולה - דף הכלי כשהפלט מוסתר",
    "הכנת מחשב חדש, ערכת נושא הזיה - קבוצות יישומים ותצורה למחשב חדש",
    "BitLocker, ערכת נושא כהה עם הדגשה כתומה - הגנה, מגיני מפתח וגיבוי מפתח שחזור",
    "יישומים מותקנים, ערכת נושא שחורה עם הדגשה ירוקה - בהגדלת יישום של 125%",
    "בעיות בהתקנים, ערכת נושא כהה עם הדגשה בצבע מגנטה - התקנים עם קוד בעיה",
    "פרטיות, ערכת נושא שחורה עם הדגשה צהובה - הגדרות והרשאות יישומים"
  ],
  "hi": [
    "Windows Update, लाल एक्सेंट वाली Black थीम - हर जाँच के लिए एक पंक्ति",
    "प्रिंटिंग, 98SE थीम - प्रिंट कतार, पोर्ट और स्पूलर की जाँचें",
    "मरम्मत के बाद मुख्य Windows सेवाएँ, हरे एक्सेंट वाली Dark थीम - 110% ऐप ज़ूम पर",
    "Microsoft Defender, बैंगनी एक्सेंट वाली Black थीम - छिपे हुए आउटपुट के साथ टूल का पेज",
    "ऑनबोर्डिंग, Delirium थीम - नए कंप्यूटर के लिए ऐप्लिकेशन और कॉन्फ़िगरेशन समूह",
    "BitLocker, नारंगी एक्सेंट वाली Dark थीम - सुरक्षा, कुंजी रक्षक और पुनर्प्राप्ति कुंजी बैकअप",
    "इंस्टॉल किए गए ऐप्लिकेशन, हरे एक्सेंट वाली Black थीम - 125% ऐप ज़ूम पर",
    "डिवाइस समस्याएँ, मैजेंटा एक्सेंट वाली Dark थीम - समस्या कोड वाले डिवाइस",
    "गोपनीयता, पीले एक्सेंट वाली Black थीम - सेटिंग और ऐप अनुमतियाँ"
  ],
  "hu": [
    "Windows Update, Fekete téma vörös kiemelőszínnel - minden ellenőrzés külön sorban",
    "Nyomtatás, 98SE téma - a nyomtatási sor, a port és a nyomtatásisor-kezelő ellenőrzése",
    "Alapvető Windows-szolgáltatások javítás után, Sötét téma zöld kiemelőszínnel - 110%-os alkalmazásnagyítással",
    "Microsoft Defender, Fekete téma lila kiemelőszínnel - az eszköz oldala rejtett kimenettel",
    "Üzembe helyezés, Delírium téma - alkalmazás- és konfigurációs csoportok egy új számítógéphez",
    "BitLocker, Sötét téma narancs kiemelőszínnel - védelem, kulcsvédők és a helyreállítási kulcs biztonsági mentése",
    "Telepített alkalmazások, Fekete téma zöld kiemelőszínnel - 125%-os alkalmazásnagyítással",
    "Eszközproblémák, Sötét téma bíbor kiemelőszínnel - hibakódot jelző eszközök",
    "Adatvédelem, Fekete téma sárga kiemelőszínnel - beállítások és alkalmazásengedélyek"
  ],
  "id": [
    "Windows Update, tema Black dengan aksen merah - satu baris untuk setiap pemeriksaan",
    "Pencetakan, tema 98SE - pemeriksaan antrean cetak, port, dan spooler",
    "Layanan inti Windows setelah perbaikan, tema Dark dengan aksen hijau - pada zoom aplikasi 110%",
    "Microsoft Defender, tema Black dengan aksen ungu - halaman alat dengan keluaran disembunyikan",
    "Onboarding, tema Delirium - grup aplikasi dan konfigurasi untuk komputer baru",
    "BitLocker, tema Dark dengan aksen oranye - perlindungan, pelindung kunci, dan pencadangan kunci pemulihan",
    "Aplikasi terinstal, tema Black dengan aksen hijau - pada zoom aplikasi 125%",
    "Masalah perangkat, tema Dark dengan aksen magenta - perangkat dengan kode masalah",
    "Privasi, tema Black dengan aksen kuning - pengaturan dan izin aplikasi"
  ],
  "it": [
    "Windows Update, tema Nero con accento rosso - una riga per ogni controllo",
    "Stampa, tema 98SE - controlli della coda, della porta e dello spooler di stampa",
    "Servizi principali di Windows dopo una riparazione, tema Scuro con accento verde - con zoom dell'app al 110%",
    "Microsoft Defender, tema Nero con accento viola - la pagina dello strumento con output nascosto",
    "Configurazione iniziale, tema Delirio - gruppi di applicazioni e configurazione per un nuovo computer",
    "BitLocker, tema Scuro con accento arancione - protezione, protezioni con chiave e backup della chiave di ripristino",
    "Applicazioni installate, tema Nero con accento verde - con zoom dell'app al 125%",
    "Problemi dei dispositivi, tema Scuro con accento magenta - dispositivi con un codice problema",
    "Privacy, tema Nero con accento giallo - impostazioni e autorizzazioni delle app"
  ],
  "ja": [
    "Windows Update、ブラックテーマ・赤のアクセント - チェックごとに 1 行",
    "印刷、98SE テーマ - 印刷キュー、ポート、スプーラーのチェック",
    "修復後の Windows のコア サービス、ダークテーマ・緑のアクセント - アプリのズーム 110%",
    "Microsoft Defender、ブラックテーマ・紫のアクセント - 出力を非表示にしたツールのページ",
    "マシンの準備、デリリウムテーマ - 新しいコンピューター向けのアプリと構成のグループ",
    "BitLocker、ダークテーマ・オレンジのアクセント - 保護、キーの保護機能、回復キーのバックアップ",
    "インストール済みアプリ、ブラックテーマ・緑のアクセント - アプリのズーム 125%",
    "デバイスの問題、ダークテーマ・マゼンタのアクセント - 問題コードのあるデバイス",
    "プライバシー、ブラックテーマ・黄のアクセント - 設定とアプリのアクセス許可"
  ],
  "kk": [
    "Windows Update, қызыл екпінді «Қара» тақырыбы - әр тексеруге бір жол",
    "Басып шығару, 98SE тақырыбы - басып шығару кезегін, портты және спулерді тексеру",
    "Жөндеуден кейінгі негізгі Windows қызметтері, жасыл екпінді «Қараңғы» тақырыбы - қолданба масштабы 110%",
    "Microsoft Defender, күлгін екпінді «Қара» тақырыбы - шығысы жасырылған құрал беті",
    "Дайындау, «Сандырақ» тақырыбы - жаңа компьютерге арналған қолданба және баптау топтары",
    "BitLocker, қызғылт сары екпінді «Қараңғы» тақырыбы - қорғау, кілт қорғағыштары және қалпына келтіру кілтінің сақтық көшірмесі",
    "Орнатылған қолданбалар, жасыл екпінді «Қара» тақырыбы - қолданба масштабы 125%",
    "Құрылғы мәселелері, қызғылт күлгін екпінді «Қараңғы» тақырыбы - ақау коды бар құрылғылар",
    "Құпиялылық, сары екпінді «Қара» тақырыбы - параметрлер және қолданба рұқсаттары"
  ],
  "ko": [
    "Windows Update, 검정 테마와 빨강 강조색 - 검사마다 한 행씩 표시",
    "인쇄, 98SE 테마 - 인쇄 대기열, 포트, 스풀러 검사",
    "복구 후의 핵심 Windows 서비스, 어둡게 테마와 녹색 강조색 - 앱 확대/축소 110%",
    "Microsoft Defender, 검정 테마와 보라 강조색 - 출력을 숨긴 도구 페이지",
    "초기 설정, 섬망 테마 - 새 컴퓨터를 위한 애플리케이션 및 구성 그룹",
    "BitLocker, 어둡게 테마와 주황 강조색 - 보호, 키 보호기, 복구 키 백업",
    "설치된 애플리케이션, 검정 테마와 녹색 강조색 - 앱 확대/축소 125%",
    "장치 문제, 어둡게 테마와 마젠타 강조색 - 문제 코드가 있는 장치",
    "개인 정보, 검정 테마와 노랑 강조색 - 설정 및 앱 권한"
  ],
  "nb": [
    "Windows Update, temaet Svart med rød aksent - én rad for hver kontroll",
    "Utskrift, temaet 98SE - kontroller av utskriftskø, port og utskriftskøtjeneste",
    "Sentrale Windows-tjenester etter en reparasjon, temaet Mørk med grønn aksent - med 110 % appzoom",
    "Microsoft Defender, temaet Svart med lilla aksent - verktøysiden med skjulte utdata",
    "Klargjøring, temaet Delirium - program- og konfigurasjonsgrupper for en ny datamaskin",
    "BitLocker, temaet Mørk med oransje aksent - beskyttelse, nøkkelbeskyttere og sikkerhetskopi av gjenopprettingsnøkkel",
    "Installerte programmer, temaet Svart med grønn aksent - med 125 % appzoom",
    "Enhetsproblemer, temaet Mørk med magenta aksent - enheter med en problemkode",
    "Personvern, temaet Svart med gul aksent - innstillinger og apptillatelser"
  ],
  "pl": [
    "Windows Update, motyw Czarny z czerwonym akcentem - jeden wiersz dla każdego sprawdzenia",
    "Drukowanie, motyw 98SE - kontrole kolejki wydruku, portu i bufora wydruku",
    "Podstawowe usługi systemu Windows po naprawie, motyw Ciemny z zielonym akcentem - przy powiększeniu aplikacji 110%",
    "Microsoft Defender, motyw Czarny z fioletowym akcentem - strona narzędzia z ukrytymi wynikami",
    "Wdrażanie, motyw Delirium - grupy aplikacji i konfiguracji dla nowego komputera",
    "BitLocker, motyw Ciemny z pomarańczowym akcentem - ochrona, funkcje ochrony klucza i kopia zapasowa klucza odzyskiwania",
    "Zainstalowane aplikacje, motyw Czarny z zielonym akcentem - przy powiększeniu aplikacji 125%",
    "Problemy z urządzeniami, motyw Ciemny z purpurowym akcentem - urządzenia z kodem problemu",
    "Prywatność, motyw Czarny z żółtym akcentem - ustawienia i uprawnienia aplikacji"
  ],
  "pt": [
    "Windows Update, tema Preto com destaque vermelho - uma linha para cada verificação",
    "Impressão, tema 98SE - verificações da fila, da porta e do spooler de impressão",
    "Serviços essenciais do Windows após um reparo, tema Escuro com destaque verde - com zoom do aplicativo em 110%",
    "Microsoft Defender, tema Preto com destaque roxo - a página da ferramenta com a saída oculta",
    "Implantação, tema Delírio - grupos de aplicativos e configuração para um computador novo",
    "BitLocker, tema Escuro com destaque laranja - proteção, protetores de chave e backup da chave de recuperação",
    "Aplicativos instalados, tema Preto com destaque verde - com zoom do aplicativo em 125%",
    "Problemas de dispositivos, tema Escuro com destaque magenta - dispositivos com um código de problema",
    "Privacidade, tema Preto com destaque amarelo - configurações e permissões de aplicativos"
  ],
  "ru": [
    "Windows Update, тема «Чёрная» с красным акцентом - отдельная строка для каждой проверки",
    "Печать, тема 98SE - проверки очереди печати, порта и диспетчера печати",
    "Основные службы Windows после восстановления, тема «Тёмная» с зелёным акцентом - при масштабе приложения 110%",
    "Microsoft Defender, тема «Чёрная» с фиолетовым акцентом - страница инструмента со скрытым выводом",
    "Подготовка, тема «Делирий» - группы приложений и параметров для нового компьютера",
    "BitLocker, тема «Тёмная» с оранжевым акцентом - защита, предохранители ключа и резервная копия ключа восстановления",
    "Установленные приложения, тема «Чёрная» с зелёным акцентом - при масштабе приложения 125%",
    "Проблемы устройств, тема «Тёмная» с пурпурным акцентом - устройства с кодом проблемы",
    "Конфиденциальность, тема «Чёрная» с жёлтым акцентом - параметры и разрешения приложений"
  ],
  "sl": [
    "Windows Update v črni temi z rdečim poudarkom. Ena vrstica za vsako preverjanje",
    "Tiskanje v temi 98SE. Preverjanja čakalne vrste, vrat in tiskanja v ozadju",
    "Osnovne storitve Windows po popravilu v temni temi z zelenim poudarkom pri 110-odstotni povečavi aplikacije",
    "Microsoft Defender v črni temi z vijoličnim poudarkom. Stran orodja s skritim izhodom",
    "Začetna priprava v temi Delirij. Skupine aplikacij in nastavitev za nov računalnik",
    "BitLocker v temni temi z oranžnim poudarkom. Zaščita, zaščite ključa in varnostno kopiranje obnovitvenega ključa",
    "Nameščene aplikacije v črni temi z zelenim poudarkom pri 125-odstotni povečavi aplikacije",
    "Težave z napravami v temni temi s škrlatnim poudarkom. Naprave s kodo težave",
    "Zasebnost v črni temi z rumenim poudarkom. Nastavitve in dovoljenja aplikacij"
  ],
  "sv": [
    "Windows Update, temat Svart med röd accent - en rad för varje kontroll",
    "Utskrift, temat 98SE - kontroller av utskriftskö, port och utskriftshanterare",
    "Grundläggande Windows-tjänster efter en reparation, temat Mörkt med grön accent - med appzoom 110 %",
    "Microsoft Defender, temat Svart med lila accent - verktygssidan med utdata dolda",
    "Introduktion, temat Delirium - program- och konfigurationsgrupper för en ny dator",
    "BitLocker, temat Mörkt med orange accent - skydd, nyckelskydd och säkerhetskopiering av återställningsnyckel",
    "Installerade program, temat Svart med grön accent - med appzoom 125 %",
    "Enhetsproblem, temat Mörkt med magenta accent - enheter med en problemkod",
    "Integritet, temat Svart med gul accent - inställningar och appbehörigheter"
  ],
  "tr": [
    "Windows Update, kırmızı vurgulu Siyah tema - her denetim için bir satır",
    "Yazdırma, 98SE teması - yazdırma kuyruğu, bağlantı noktası ve biriktirici denetimleri",
    "Onarım sonrası temel Windows hizmetleri, yeşil vurgulu Koyu tema - %110 uygulama yakınlaştırmasıyla",
    "Microsoft Defender, mor vurgulu Siyah tema - çıktısı gizlenmiş araç sayfası",
    "Kurulum, Hezeyan teması - yeni bir bilgisayar için uygulama ve yapılandırma grupları",
    "BitLocker, turuncu vurgulu Koyu tema - koruma, anahtar koruyucuları ve kurtarma anahtarı yedeği",
    "Yüklü uygulamalar, yeşil vurgulu Siyah tema - %125 uygulama yakınlaştırmasıyla",
    "Aygıt sorunları, macenta vurgulu Koyu tema - sorun kodu olan aygıtlar",
    "Gizlilik, sarı vurgulu Siyah tema - ayarlar ve uygulama izinleri"
  ],
  "uk": [
    "Windows Update, тема «Чорна» з червоним акцентом - окремий рядок для кожної перевірки",
    "Друк, тема 98SE - перевірки черги друку, порту та диспетчера друку",
    "Основні служби Windows після відновлення, тема «Темна» із зеленим акцентом - з масштабом застосунку 110%",
    "Microsoft Defender, тема «Чорна» з фіолетовим акцентом - сторінка інструмента з прихованим виводом",
    "Підготовка, тема «Марення» - групи застосунків і параметрів для нового комп'ютера",
    "BitLocker, тема «Темна» з помаранчевим акцентом - захист, засоби захисту ключа та резервна копія ключа відновлення",
    "Установлені застосунки, тема «Чорна» із зеленим акцентом - з масштабом застосунку 125%",
    "Проблеми пристроїв, тема «Темна» з пурпуровим акцентом - пристрої з кодом проблеми",
    "Конфіденційність, тема «Чорна» з жовтим акцентом - параметри та дозволи застосунків"
  ],
  "ur": [
    "Windows Update، سیاہ تھیم سرخ ایکسنٹ کے ساتھ - ہر جانچ کے لیے ایک قطار",
    "پرنٹنگ، 98SE تھیم - پرنٹ قطار، پورٹ اور اسپولر کی جانچیں",
    "مرمت کے بعد Windows کی بنیادی سروسز، گہری تھیم سبز ایکسنٹ کے ساتھ - 110% ایپ زوم پر",
    "Microsoft Defender، سیاہ تھیم جامنی ایکسنٹ کے ساتھ - چھپے ہوئے آؤٹ پٹ کے ساتھ ٹول کا صفحہ",
    "آغازی سیٹ اپ، ہذیان تھیم - نئے کمپیوٹر کے لیے ایپلیکیشن اور ترتیب کے گروپس",
    "BitLocker، گہری تھیم نارنجی ایکسنٹ کے ساتھ - تحفظ، کی پروٹیکٹرز اور ریکوری کی کا بیک اپ",
    "انسٹال شدہ ایپلیکیشنز، سیاہ تھیم سبز ایکسنٹ کے ساتھ - 125% ایپ زوم پر",
    "ڈیوائس کے مسائل، گہری تھیم میجنٹا ایکسنٹ کے ساتھ - مسئلے کے کوڈ والی ڈیوائسز",
    "رازداری، سیاہ تھیم پیلے ایکسنٹ کے ساتھ - ترتیبات اور ایپ کی اجازتیں"
  ],
  "vi": [
    "Windows Update, chủ đề Đen với màu nhấn đỏ - mỗi mục kiểm tra một hàng",
    "In ấn, chủ đề 98SE - kiểm tra hàng đợi in, cổng và bộ đệm in",
    "Dịch vụ Windows cốt lõi sau khi sửa chữa, chủ đề Tối với màu nhấn xanh lá - thu phóng ứng dụng 110%",
    "Microsoft Defender, chủ đề Đen với màu nhấn tím - trang công cụ với đầu ra ẩn",
    "Chuẩn bị máy, chủ đề Mê sảng - nhóm ứng dụng và cấu hình cho máy tính mới",
    "BitLocker, chủ đề Tối với màu nhấn cam - bảo vệ, trình bảo vệ khóa và sao lưu khóa khôi phục",
    "Ứng dụng đã cài đặt, chủ đề Đen với màu nhấn xanh lá - thu phóng ứng dụng 125%",
    "Sự cố thiết bị, chủ đề Tối với màu nhấn đỏ tươi - các thiết bị có mã sự cố",
    "Quyền riêng tư, chủ đề Đen với màu nhấn vàng - cài đặt và quyền của ứng dụng"
  ],
  "zh-cn": [
    "Windows 更新，黑色主题，红色强调色：每项检查占一行",
    "打印，98SE 主题：打印队列、端口和后台处理程序检查",
    "修复后的 Windows 核心服务，深色主题，绿色强调色：应用缩放 110%",
    "Microsoft Defender，黑色主题，紫色强调色：隐藏输出的工具页面",
    "机器准备，谵妄主题：新电脑的应用和配置组",
    "BitLocker，深色主题，橙色强调色：保护、密钥保护器和恢复密钥备份",
    "已安装的应用，黑色主题，绿色强调色：应用缩放 125%",
    "设备问题，深色主题，品红色强调色：带有问题代码的设备",
    "隐私，黑色主题，黄色强调色：设置和应用权限"
  ],
  "zh": [
    "Windows Update，黑色主題，紅色強調色：每項檢查各佔一列",
    "列印，98SE 主題：列印佇列、連接埠與多工緩衝處理器檢查",
    "修復後的 Windows 核心服務，深色主題，綠色強調色：應用程式縮放 110%",
    "Microsoft Defender，黑色主題，紫色強調色：隱藏輸出的工具頁面",
    "電腦準備，譫妄主題：新電腦的應用程式與設定群組",
    "BitLocker，深色主題，橙色強調色：保護、金鑰保護裝置與修復金鑰備份",
    "已安裝的應用程式，黑色主題，綠色強調色：應用程式縮放 125%",
    "裝置問題，深色主題，洋紅色強調色：帶有問題代碼的裝置",
    "隱私，黑色主題，黃色強調色：設定與應用程式權限"
  ]
  };
  Object.keys(texts).forEach(function (locale) {
    if (!I18N[locale]) return;
    keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
  });
}());
