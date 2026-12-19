// KillerMCP 2.0 on the MCP page, in every language. The English text is in mcp.html.
// Load after the other kb-i18n files and before kb.js.
(function () {
  var keys = ["mcp_linux", "kb_tool_focus_t", "kb_tool_focus_b"];
  var texts = {
  "ar": [
      "يعمل KillerMCP أيضًا على Linux بنظام 64 بت، لكن أدوات KillerBench فيه تعمل على Windows فقط. <a href=\"https://killertools.net/mcp\">تنزيلات Linux والإعداد</a>",
      "فحوصات مركّزة",
      "افحص مجالًا واحدًا في كل مرة، مثل الطباعة أو Windows Update أو برامج التثبيت أو التخزين أو جدار الحماية أو إعدادات الوكيل أو الشبكة."
  ],
  "he": [
      "KillerMCP פועל גם ב-Linux של 64 סיביות, אבל כלי KillerBench שלו פועלים רק ב-Windows. <a href=\"https://killertools.net/mcp\">הורדות והגדרה ל-Linux</a>",
      "בדיקות ממוקדות",
      "בדיקת תחום אחד בכל פעם, למשל הדפסה, Windows Update, מתקינים, אחסון, חומת אש, פרוקסי או הגדרות רשת."
  ],
  "fa": [
      "KillerMCP روی Linux ۶۴ بیتی هم اجرا می‌شود، اما ابزارهای KillerBench آن فقط روی Windows کار می‌کنند. <a href=\"https://killertools.net/mcp\">دانلودها و راه‌اندازی Linux</a>",
      "بررسی‌های متمرکز",
      "هر بار یک حوزه را بررسی می‌کند، مثلاً چاپ، Windows Update، نصب‌کننده‌ها، ذخیره‌سازی، فایروال، پروکسی یا تنظیمات شبکه."
  ],
  "ur": [
      "KillerMCP 64 بٹ Linux پر بھی چلتا ہے، لیکن اس کے KillerBench ٹولز صرف Windows پر کام کرتے ہیں۔ <a href=\"https://killertools.net/mcp\">Linux ڈاؤن لوڈز اور سیٹ اپ</a>",
      "توجہ مرکوز جانچیں",
      "ایک وقت میں ایک شعبے کی جانچ کریں، جیسے پرنٹنگ، Windows Update، انسٹالرز، اسٹوریج، فائر وال، پراکسی یا نیٹ ورک کی ترتیبات۔"
  ],
  "hi": [
      "KillerMCP 64-बिट Linux पर भी चलता है, लेकिन इसके KillerBench टूल केवल Windows पर काम करते हैं। <a href=\"https://killertools.net/mcp\">Linux डाउनलोड और सेटअप</a>",
      "केंद्रित जाँच",
      "एक बार में एक क्षेत्र जाँचें, जैसे प्रिंटिंग, Windows Update, इंस्टॉलर, स्टोरेज, फ़ायरवॉल, प्रॉक्सी या नेटवर्क सेटिंग।"
  ],
  "id": [
      "KillerMCP juga berjalan di Linux 64-bit, tetapi alat KillerBench-nya hanya berfungsi di Windows. <a href=\"https://killertools.net/mcp\">Unduhan dan penyiapan Linux</a>",
      "Pemeriksaan terfokus",
      "Periksa satu area dalam satu waktu, seperti pencetakan, Windows Update, penginstal, penyimpanan, firewall, proxy, atau pengaturan jaringan."
  ],
  "bn": [
      "KillerMCP ৬৪-বিট Linux-এও চলে, কিন্তু এর KillerBench টুল শুধু Windows-এ কাজ করে। <a href=\"https://killertools.net/mcp\">Linux ডাউনলোড ও সেটআপ</a>",
      "নির্দিষ্ট পরীক্ষা",
      "একবারে একটি ক্ষেত্র পরীক্ষা করে, যেমন প্রিন্টিং, Windows Update, ইনস্টলার, স্টোরেজ, ফায়ারওয়াল, প্রক্সি বা নেটওয়ার্ক সেটিংস।"
  ],
  "cs": [
      "KillerMCP běží také na 64bitovém Linuxu, ale jeho nástroje KillerBench fungují pouze ve Windows. <a href=\"https://killertools.net/mcp\">Stažení a nastavení pro Linux</a>",
      "Cílené kontroly",
      "Kontroluje vždy jednu oblast, například tisk, Windows Update, instalační programy, úložiště, bránu firewall, proxy nebo nastavení sítě."
  ],
  "de": [
      "KillerMCP läuft auch unter 64-Bit-Linux, aber seine KillerBench-Werkzeuge funktionieren nur unter Windows. <a href=\"https://killertools.net/mcp\">Linux-Downloads und Einrichtung</a>",
      "Gezielte Prüfungen",
      "Prüft jeweils einen Bereich, etwa Drucken, Windows Update, Installationsprogramme, Speicher, Firewall, Proxy oder Netzwerkeinstellungen."
  ],
  "es": [
      "KillerMCP también funciona en Linux de 64 bits, pero sus herramientas de KillerBench solo funcionan en Windows. <a href=\"https://killertools.net/mcp\">Descargas y configuración de Linux</a>",
      "Comprobaciones específicas",
      "Comprueba un área cada vez, como la impresión, Windows Update, los instaladores, el almacenamiento, el firewall, el proxy o la configuración de red."
  ],
  "fr": [
      "KillerMCP fonctionne aussi sous Linux 64 bits, mais ses outils KillerBench ne fonctionnent que sous Windows. <a href=\"https://killertools.net/mcp\">Téléchargements et configuration pour Linux</a>",
      "Vérifications ciblées",
      "Vérifie un domaine à la fois, comme l'impression, Windows Update, les programmes d'installation, le stockage, le pare-feu, le proxy ou les paramètres réseau."
  ],
  "it": [
      "KillerMCP funziona anche su Linux a 64 bit, ma i suoi strumenti di KillerBench funzionano solo su Windows. <a href=\"https://killertools.net/mcp\">Download e configurazione per Linux</a>",
      "Controlli mirati",
      "Controlla un'area alla volta, come stampa, Windows Update, programmi di installazione, archiviazione, firewall, proxy o impostazioni di rete."
  ],
  "ja": [
      "KillerMCP は 64 ビット版 Linux でも動作しますが、KillerBench のツールは Windows でのみ動作します。<a href=\"https://killertools.net/mcp\">Linux のダウンロードとセットアップ</a>",
      "的を絞ったチェック",
      "印刷、Windows Update、インストーラー、ストレージ、ファイアウォール、プロキシ、ネットワーク設定など、1 つの領域ずつ確認します。"
  ],
  "ko": [
      "KillerMCP는 64비트 Linux에서도 실행되지만, KillerBench 도구는 Windows에서만 작동합니다. <a href=\"https://killertools.net/mcp\">Linux 다운로드 및 설정</a>",
      "집중 점검",
      "인쇄, Windows Update, 설치 프로그램, 저장소, 방화벽, 프록시, 네트워크 설정 같은 영역을 한 번에 하나씩 점검합니다."
  ],
  "kk": [
      "KillerMCP 64 биттік Linux жүйесінде де жұмыс істейді, бірақ оның KillerBench құралдары тек Windows жүйесінде жұмыс істейді. <a href=\"https://killertools.net/mcp\">Linux жүктеп алу және орнату</a>",
      "Мақсатты тексерулер",
      "Бір уақытта бір аймақты тексереді, мысалы басып шығару, Windows Update, орнатқыштар, жад, брандмауэр, прокси немесе желі параметрлері."
  ],
  "nb": [
      "KillerMCP kjører også på 64-biters Linux, men KillerBench-verktøyene fungerer bare på Windows. <a href=\"https://killertools.net/mcp\">Linux-nedlastinger og oppsett</a>",
      "Målrettede kontroller",
      "Kontrollerer ett område om gangen, for eksempel utskrift, Windows Update, installasjonsprogrammer, lagring, brannmur, proxy eller nettverksinnstillinger."
  ],
  "pl": [
      "KillerMCP działa także w 64-bitowym systemie Linux, ale jego narzędzia KillerBench działają tylko w systemie Windows. <a href=\"https://killertools.net/mcp\">Pobieranie i konfiguracja dla systemu Linux</a>",
      "Ukierunkowane kontrole",
      "Sprawdza po jednym obszarze, na przykład drukowanie, Windows Update, instalatory, pamięć masową, zaporę, serwer proxy lub ustawienia sieci."
  ],
  "hu": [
      "A KillerMCP 64 bites Linuxon is fut, de a KillerBench-eszközei csak Windowson működnek. <a href=\"https://killertools.net/mcp\">Linux-letöltések és beállítás</a>",
      "Célzott ellenőrzések",
      "Egyszerre egy területet ellenőriz, például a nyomtatást, a Windows Update-et, a telepítőket, a tárolást, a tűzfalat, a proxyt vagy a hálózati beállításokat."
  ],
  "pt": [
      "O KillerMCP também funciona no Linux de 64 bits, mas as ferramentas do KillerBench funcionam apenas no Windows. <a href=\"https://killertools.net/mcp\">Downloads e configuração para Linux</a>",
      "Verificações focadas",
      "Verifica uma área por vez, como impressão, Windows Update, instaladores, armazenamento, firewall, proxy ou configurações de rede."
  ],
  "ru": [
      "KillerMCP работает и в 64-разрядной Linux, но его инструменты KillerBench работают только в Windows. <a href=\"https://killertools.net/mcp\">Загрузки и настройка для Linux</a>",
      "Точечные проверки",
      "Проверяет по одной области за раз, например печать, Windows Update, установщики, хранилище, брандмауэр, прокси или сетевые параметры."
  ],
  "sl": [
      "KillerMCP deluje tudi v 64-bitnem sistemu Linux, vendar orodja KillerBench delujejo samo v sistemu Windows. <a href=\"https://killertools.net/mcp\">Prenosi in nastavitev za Linux</a>",
      "Ciljni pregledi",
      "Preveri eno področje naenkrat, na primer tiskanje, Windows Update, namestitvene programe, shrambo, požarni zid, posredniški strežnik ali omrežne nastavitve."
  ],
  "sv": [
      "KillerMCP körs även på 64-bitars Linux, men KillerBench-verktygen fungerar bara på Windows. <a href=\"https://killertools.net/mcp\">Linux-nedladdningar och installation</a>",
      "Riktade kontroller",
      "Kontrollera ett område i taget, till exempel utskrift, Windows Update, installationsprogram, lagring, brandvägg, proxy eller nätverksinställningar."
  ],
  "tr": [
      "KillerMCP 64 bit Linux üzerinde de çalışır, ancak KillerBench araçları yalnızca Windows'ta çalışır. <a href=\"https://killertools.net/mcp\">Linux indirmeleri ve kurulum</a>",
      "Odaklı denetimler",
      "Her seferinde tek bir alanı denetler, örneğin yazdırma, Windows Update, yükleyiciler, depolama, güvenlik duvarı, ara sunucu veya ağ ayarları."
  ],
  "uk": [
      "KillerMCP працює і в 64-бітній Linux, але його інструменти KillerBench працюють лише у Windows. <a href=\"https://killertools.net/mcp\">Завантаження та налаштування для Linux</a>",
      "Цільові перевірки",
      "Перевіряє по одній ділянці за раз, наприклад друк, Windows Update, інсталятори, сховище, брандмауер, проксі або мережеві параметри."
  ],
  "vi": [
      "KillerMCP cũng chạy trên Linux 64 bit, nhưng các công cụ KillerBench của nó chỉ hoạt động trên Windows. <a href=\"https://killertools.net/mcp\">Tải xuống và thiết lập cho Linux</a>",
      "Kiểm tra có trọng tâm",
      "Kiểm tra từng khu vực một, chẳng hạn như in ấn, Windows Update, trình cài đặt, lưu trữ, tường lửa, proxy hoặc cài đặt mạng."
  ],
  "zh-cn": [
      "KillerMCP 也可在 64 位 Linux 上运行，但其 KillerBench 工具只能在 Windows 上使用。<a href=\"https://killertools.net/mcp\">Linux 下载与设置</a>",
      "针对性检查",
      "一次检查一个方面，例如打印、Windows 更新、安装程序、存储、防火墙、代理或网络设置。"
  ],
  "zh": [
      "KillerMCP 也可在 64 位元 Linux 上執行，但其 KillerBench 工具只能在 Windows 上使用。<a href=\"https://killertools.net/mcp\">Linux 下載與設定</a>",
      "針對性檢查",
      "一次檢查一個面向，例如列印、Windows Update、安裝程式、儲存體、防火牆、Proxy 或網路設定。"
  ]
  };
  Object.keys(texts).forEach(function (locale) {
    if (!I18N[locale]) return;
    keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
  });
}());
