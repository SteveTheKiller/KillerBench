// The MCP page's focused checks, in every language. The English text is in mcp.html.
// Load after the other kb-i18n files and before kb.js.
(function () {
  var keys = ["kb_tool_focus_t", "kb_tool_focus_b"];
  var texts = {
  "ar": [
      "فحوصات مركّزة",
      "افحص مجالًا واحدًا في كل مرة، مثل الطباعة أو Windows Update أو برامج التثبيت أو التخزين أو جدار الحماية أو إعدادات الشبكة."
  ],
  "he": [
      "בדיקות ממוקדות",
      "בדיקת תחום אחד בכל פעם, למשל הדפסה, Windows Update, מתקינים, אחסון, חומת אש או הגדרות רשת."
  ],
  "fa": [
      "بررسی‌های متمرکز",
      "هر بار یک حوزه را بررسی می‌کند، مثلاً چاپ، Windows Update، نصب‌کننده‌ها، ذخیره‌سازی، فایروال یا تنظیمات شبکه."
  ],
  "ur": [
      "توجہ مرکوز جانچیں",
      "ایک وقت میں ایک شعبے کی جانچ کریں، جیسے پرنٹنگ، Windows Update، انسٹالرز، اسٹوریج، فائر وال یا نیٹ ورک کی ترتیبات۔"
  ],
  "hi": [
      "केंद्रित जाँच",
      "एक बार में एक क्षेत्र जाँचें, जैसे प्रिंटिंग, Windows Update, इंस्टॉलर, स्टोरेज, फ़ायरवॉल या नेटवर्क सेटिंग।"
  ],
  "id": [
      "Pemeriksaan terfokus",
      "Periksa satu area dalam satu waktu, seperti pencetakan, Windows Update, penginstal, penyimpanan, firewall, atau pengaturan jaringan."
  ],
  "bn": [
      "নির্দিষ্ট পরীক্ষা",
      "একবারে একটি ক্ষেত্র পরীক্ষা করে, যেমন প্রিন্টিং, Windows Update, ইনস্টলার, স্টোরেজ, ফায়ারওয়াল বা নেটওয়ার্ক সেটিংস।"
  ],
  "cs": [
      "Cílené kontroly",
      "Kontroluje vždy jednu oblast, například tisk, Windows Update, instalační programy, úložiště, bránu firewall nebo nastavení sítě."
  ],
  "de": [
      "Gezielte Prüfungen",
      "Prüft jeweils einen Bereich, etwa Drucken, Windows Update, Installationsprogramme, Speicher, Firewall oder Netzwerkeinstellungen."
  ],
  "es": [
      "Comprobaciones específicas",
      "Comprueba un área cada vez, como la impresión, Windows Update, los instaladores, el almacenamiento, el firewall o la configuración de red."
  ],
  "fr": [
      "Vérifications ciblées",
      "Vérifie un domaine à la fois, comme l'impression, Windows Update, les programmes d'installation, le stockage, le pare-feu ou les paramètres réseau."
  ],
  "it": [
      "Controlli mirati",
      "Controlla un'area alla volta, come stampa, Windows Update, programmi di installazione, archiviazione, firewall o impostazioni di rete."
  ],
  "ja": [
      "的を絞ったチェック",
      "印刷、Windows Update、インストーラー、ストレージ、ファイアウォール、ネットワーク設定など、1 つの領域ずつ確認します。"
  ],
  "ko": [
      "집중 점검",
      "인쇄, Windows Update, 설치 프로그램, 저장소, 방화벽, 네트워크 설정 같은 영역을 한 번에 하나씩 점검합니다."
  ],
  "kk": [
      "Мақсатты тексерулер",
      "Бір уақытта бір аймақты тексереді, мысалы басып шығару, Windows Update, орнатқыштар, жад, брандмауэр немесе желі параметрлері."
  ],
  "nb": [
      "Målrettede kontroller",
      "Kontrollerer ett område om gangen, for eksempel utskrift, Windows Update, installasjonsprogrammer, lagring, brannmur eller nettverksinnstillinger."
  ],
  "pl": [
      "Ukierunkowane kontrole",
      "Sprawdza po jednym obszarze, na przykład drukowanie, Windows Update, instalatory, pamięć masową, zaporę lub ustawienia sieci."
  ],
  "hu": [
      "Célzott ellenőrzések",
      "Egyszerre egy területet ellenőriz, például a nyomtatást, a Windows Update-et, a telepítőket, a tárolást, a tűzfalat vagy a hálózati beállításokat."
  ],
  "pt": [
      "Verificações focadas",
      "Verifica uma área por vez, como impressão, Windows Update, instaladores, armazenamento, firewall ou configurações de rede."
  ],
  "ru": [
      "Точечные проверки",
      "Проверяет по одной области за раз, например печать, Windows Update, установщики, хранилище, брандмауэр или сетевые параметры."
  ],
  "sl": [
      "Ciljni pregledi",
      "Preveri eno področje naenkrat, na primer tiskanje, Windows Update, namestitvene programe, shrambo, požarni zid ali omrežne nastavitve."
  ],
  "sv": [
      "Riktade kontroller",
      "Kontrollera ett område i taget, till exempel utskrift, Windows Update, installationsprogram, lagring, brandvägg eller nätverksinställningar."
  ],
  "tr": [
      "Odaklı denetimler",
      "Her seferinde tek bir alanı denetler, örneğin yazdırma, Windows Update, yükleyiciler, depolama, güvenlik duvarı veya ağ ayarları."
  ],
  "uk": [
      "Цільові перевірки",
      "Перевіряє по одній ділянці за раз, наприклад друк, Windows Update, інсталятори, сховище, брандмауер або мережеві параметри."
  ],
  "vi": [
      "Kiểm tra có trọng tâm",
      "Kiểm tra từng khu vực một, chẳng hạn như in ấn, Windows Update, trình cài đặt, lưu trữ, tường lửa hoặc cài đặt mạng."
  ],
  "zh-cn": [
      "针对性检查",
      "一次检查一个方面，例如打印、Windows 更新、安装程序、存储、防火墙或网络设置。"
  ],
  "zh": [
      "針對性檢查",
      "一次檢查一個面向，例如列印、Windows Update、安裝程式、儲存體、防火牆或網路設定。"
  ]
  };
  Object.keys(texts).forEach(function (locale) {
    if (!I18N[locale]) return;
    keys.forEach(function (key, i) { I18N[locale][key] = texts[locale][i]; });
  });
}());
