// Texte, die es nur in der Unity-Fassung gibt (Einstellungen, HUD-Zusätze) – in denselben 6 Sprachen wie das Web-Spiel.
// Reihenfolge je Eintrag: de, en, fr, es, it, tr. Alles andere kommt aus src/i18n (LumiText).
using System.Collections.Generic;

namespace Lumi
{
    static class LumiTextExtra
    {
        static readonly string[] Order = { "de", "en", "fr", "es", "it", "tr" };

        public static string Get(string key, string lang)
        {
            if (!T.TryGetValue(key, out var v)) return null;
            int i = System.Array.IndexOf(Order, lang);
            return v[i < 0 ? 0 : i];
        }

        static readonly Dictionary<string, string[]> T = new Dictionary<string, string[]>
        {
            // Menü
            // Auto-Update
            { "u.update",       new[] { "Update auf {v} installieren", "Install update {v}", "Installer la mise à jour {v}", "Instalar actualización {v}", "Installa aggiornamento {v}", "{v} güncellemesini yükle" } },
            { "u.updateAvail",  new[] { "Neue Version {v} verfügbar – im Hauptmenü installieren", "New version {v} available – install it from the main menu", "Nouvelle version {v} disponible – à installer depuis le menu principal", "Nueva versión {v} disponible – instálala desde el menú principal", "Nuova versione {v} disponibile – installala dal menu principale", "Yeni sürüm {v} hazır – ana menüden yükle" } },
            { "u.updating",     new[] { "Update {v} wird geladen …", "Downloading update {v} …", "Téléchargement de la mise à jour {v} …", "Descargando actualización {v} …", "Download aggiornamento {v} …", "{v} güncellemesi indiriliyor …" } },
            { "u.updateVerify", new[] { "Prüfe Datei …", "Checking file …", "Vérification du fichier …", "Comprobando archivo …", "Verifica file …", "Dosya kontrol ediliyor …" } },
            { "u.updateStart",  new[] { "Installer startet – LUMI startet gleich neu", "Starting installer – LUMI will restart", "Lancement de l'installateur – LUMI va redémarrer", "Iniciando instalador – LUMI se reiniciará", "Avvio installer – LUMI si riavvierà", "Yükleyici başlıyor – LUMI yeniden başlayacak" } },
            { "u.updateFail",   new[] { "Update fehlgeschlagen.", "Update failed.", "Échec de la mise à jour.", "La actualización falló.", "Aggiornamento non riuscito.", "Güncelleme başarısız." } },
            { "u.autoUpdate",   new[] { "Nach Updates suchen", "Check for updates", "Rechercher des mises à jour", "Buscar actualizaciones", "Cerca aggiornamenti", "Güncellemeleri denetle" } },
            { "u.version",      new[] { "Version", "Version", "Version", "Versión", "Versione", "Sürüm" } },
            { "u.settings",   new[] { "Einstellungen", "Settings", "Paramètres", "Ajustes", "Impostazioni", "Ayarlar" } },
            { "u.audio",      new[] { "Audio", "Audio", "Audio", "Audio", "Audio", "Ses" } },
            { "u.game",       new[] { "Spiel", "Game", "Jeu", "Juego", "Gioco", "Oyun" } },
            { "u.yes",        new[] { "Ja", "Yes", "Oui", "Sí", "Sì", "Evet" } },
            { "u.no",         new[] { "Nein", "No", "Non", "No", "No", "Hayır" } },
            { "u.auto",       new[] { "Automatisch", "Automatic", "Automatique", "Automático", "Automatico", "Otomatik" } },
            { "u.hintSettings", new[] {
                "Pfeile/Stick: wählen und ändern   ·   Q/E bzw. LB/RB: Reiter   ·   Enter/A: ändern   ·   Esc/B: zurück",
                "Arrows/stick: select and change   ·   Q/E or LB/RB: tabs   ·   Enter/A: change   ·   Esc/B: back",
                "Flèches/stick : choisir et modifier   ·   Q/E ou LB/RB : onglets   ·   Entrée/A : modifier   ·   Échap/B : retour",
                "Flechas/stick: elegir y cambiar   ·   Q/E o LB/RB: pestañas   ·   Intro/A: cambiar   ·   Esc/B: volver",
                "Frecce/stick: scegli e modifica   ·   Q/E o LB/RB: schede   ·   Invio/A: modifica   ·   Esc/B: indietro",
                "Oklar/çubuk: seç ve değiştir   ·   Q/E veya LB/RB: sekmeler   ·   Enter/A: değiştir   ·   Esc/B: geri" } },
            { "u.hintMenu", new[] {
                "Pfeile/Stick: wählen   ·   Enter/A: bestätigen   ·   Esc/B: zurück",
                "Arrows/stick: select   ·   Enter/A: confirm   ·   Esc/B: back",
                "Flèches/stick : choisir   ·   Entrée/A : valider   ·   Échap/B : retour",
                "Flechas/stick: elegir   ·   Intro/A: confirmar   ·   Esc/B: volver",
                "Frecce/stick: scegli   ·   Invio/A: conferma   ·   Esc/B: indietro",
                "Oklar/çubuk: seç   ·   Enter/A: onayla   ·   Esc/B: geri" } },
            // Grafik
            { "u.raytracing", new[] { "Raytracing", "Ray tracing", "Ray tracing", "Trazado de rayos", "Ray tracing", "Işın izleme" } },
            { "u.notAvail",   new[] { "nicht verfügbar", "not available", "indisponible", "no disponible", "non disponibile", "kullanılamaz" } },
            { "u.quality",    new[] { "Grafikqualität", "Graphics quality", "Qualité graphique", "Calidad gráfica", "Qualità grafica", "Grafik kalitesi" } },
            { "u.q0",         new[] { "Niedrig", "Low", "Basse", "Baja", "Bassa", "Düşük" } },
            { "u.q1",         new[] { "Mittel", "Medium", "Moyenne", "Media", "Media", "Orta" } },
            { "u.q2",         new[] { "Hoch", "High", "Haute", "Alta", "Alta", "Yüksek" } },
            { "u.q3",         new[] { "Ultra", "Ultra", "Ultra", "Ultra", "Ultra", "Ultra" } },
            { "u.display",    new[] { "Anzeigemodus", "Display mode", "Mode d'affichage", "Modo de pantalla", "Modalità schermo", "Ekran modu" } },
            { "u.d0",         new[] { "Randloses Vollbild", "Borderless fullscreen", "Plein écran sans bordure", "Pantalla completa sin bordes", "Schermo intero senza bordi", "Kenarlıksız tam ekran" } },
            { "u.d1",         new[] { "Exklusiv-Vollbild", "Exclusive fullscreen", "Plein écran exclusif", "Pantalla completa exclusiva", "Schermo intero esclusivo", "Özel tam ekran" } },
            { "u.d2",         new[] { "Fenster", "Windowed", "Fenêtré", "Ventana", "Finestra", "Pencere" } },
            { "u.resolution", new[] { "Auflösung", "Resolution", "Résolution", "Resolución", "Risoluzione", "Çözünürlük" } },
            { "u.screen",     new[] { "Bildschirm", "Screen", "Écran", "Pantalla", "Schermo", "Ekran" } },
            { "u.vsync",      new[] { "V-Sync", "V-Sync", "V-Sync", "V-Sync", "V-Sync", "V-Sync" } },
            { "u.fpsLimit",   new[] { "Bildrate begrenzen", "Frame rate limit", "Limite d'images", "Límite de fotogramas", "Limite fotogrammi", "Kare hızı sınırı" } },
            { "u.unlimited",  new[] { "unbegrenzt", "unlimited", "illimité", "ilimitado", "illimitato", "sınırsız" } },
            { "u.fov",        new[] { "Sichtfeld", "Field of view", "Champ de vision", "Campo de visión", "Campo visivo", "Görüş alanı" } },
            { "u.brightness", new[] { "Helligkeit", "Brightness", "Luminosité", "Brillo", "Luminosità", "Parlaklık" } },
            // Hochskalierung (Namen der Stufen)
            { "u.upAuto",     new[] { "Automatisch", "Automatic", "Automatique", "Automático", "Automatico", "Otomatik" } },
            { "u.upQuality",  new[] { "DLSS Qualität", "DLSS Quality", "DLSS Qualité", "DLSS Calidad", "DLSS Qualità", "DLSS Kalite" } },
            { "u.upBalanced", new[] { "DLSS Ausgewogen", "DLSS Balanced", "DLSS Équilibré", "DLSS Equilibrado", "DLSS Bilanciato", "DLSS Dengeli" } },
            { "u.upPerf",     new[] { "DLSS Leistung", "DLSS Performance", "DLSS Performance", "DLSS Rendimiento", "DLSS Prestazioni", "DLSS Performans" } },
            { "u.upNative",   new[] { "Nativ (TAA)", "Native (TAA)", "Natif (TAA)", "Nativo (TAA)", "Nativo (TAA)", "Doğal (TAA)" } },
            // Audio
            { "u.master",     new[] { "Gesamtlautstärke", "Master volume", "Volume général", "Volumen general", "Volume generale", "Ana ses" } },
            { "u.music",      new[] { "Musik", "Music", "Musique", "Música", "Musica", "Müzik" } },
            { "u.effects",    new[] { "Effekte", "Effects", "Effets", "Efectos", "Effetti", "Efektler" } },
            // Steuerung
            { "u.mouseSens",  new[] { "Maus-Empfindlichkeit", "Mouse sensitivity", "Sensibilité de la souris", "Sensibilidad del ratón", "Sensibilità del mouse", "Fare hassasiyeti" } },
            { "u.padSens",    new[] { "Controller-Empfindlichkeit", "Controller sensitivity", "Sensibilité de la manette", "Sensibilidad del mando", "Sensibilità del controller", "Kumanda hassasiyeti" } },
            { "u.invertY",    new[] { "Kamera Y umkehren", "Invert camera Y", "Inverser l'axe Y", "Invertir eje Y", "Inverti asse Y", "Kamera Y eksenini ters çevir" } },
            { "u.action",     new[] { "Aktion", "Action", "Action", "Acción", "Azione", "Eylem" } },
            { "u.keyboard",   new[] { "Tastatur/Maus", "Keyboard/mouse", "Clavier/souris", "Teclado/ratón", "Tastiera/mouse", "Klavye/fare" } },
            { "u.controller", new[] { "Controller", "Controller", "Manette", "Mando", "Controller", "Kumanda" } },
            { "u.c0", new[] { "Laufen / Kamera", "Move / camera", "Courir / caméra", "Correr / cámara", "Correre / visuale", "Koş / kamera" } },
            { "u.c1", new[] { "Springen, Doppelsprung", "Jump, double jump", "Sauter, double saut", "Saltar, doble salto", "Salto, doppio salto", "Zıpla, çift zıplama" } },
            { "u.c2", new[] { "Drehung", "Spin", "Toupie", "Giro", "Giravolta", "Dönüş" } },
            { "u.c3", new[] { "Stampfen (in der Luft)", "Ground pound (in the air)", "Écrasement (en l'air)", "Pisotón (en el aire)", "Schianto (in aria)", "Yere vuruş (havada)" } },
            { "u.c4", new[] { "Röhre betreten / sprechen", "Enter pipe / talk", "Entrer dans le tuyau / parler", "Entrar en tubería / hablar", "Entra nel tubo / parla", "Boruya gir / konuş" } },
            { "u.c5", new[] { "Pause / Menü", "Pause / menu", "Pause / menu", "Pausa / menú", "Pausa / menu", "Duraklat / menü" } },
            { "u.c6", new[] { "Hochskalierung wechseln", "Change upscaling", "Changer la mise à l'échelle", "Cambiar escalado", "Cambia upscaling", "Ölçeklemeyi değiştir" } },
            { "u.c7", new[] { "Grafik-Info", "Graphics info", "Infos graphiques", "Info gráfica", "Info grafica", "Grafik bilgisi" } },
            { "u.c8", new[] { "Raytracing an/aus", "Ray tracing on/off", "Ray tracing on/off", "Trazado de rayos sí/no", "Ray tracing on/off", "Işın izleme aç/kapat" } },
            { "u.c9", new[] { "Beenden", "Quit", "Quitter", "Salir", "Esci", "Çık" } },
            { "u.lbm",   new[] { "linke Maustaste / J", "left mouse button / J", "clic gauche / J", "clic izquierdo / J", "tasto sinistro / J", "sol fare tuşu / J" } },
            { "u.shift", new[] { "Umschalt / C", "Shift / C", "Maj / C", "Mayús / C", "Maiusc / C", "Shift / C" } },
            { "u.space", new[] { "Leertaste", "Space", "Espace", "Espacio", "Spazio", "Boşluk" } },
            { "u.sticks", new[] { "linker / rechter Stick", "left / right stick", "stick gauche / droit", "stick izquierdo / derecho", "stick sinistro / destro", "sol / sağ çubuk" } },
            // HUD und Meldungen
            { "u.hearts",     new[] { "Herzen", "Hearts", "Cœurs", "Corazones", "Cuori", "Kalpler" } },
            { "u.bossGateAt", new[] { "Boss-Tor ab {n}", "boss gate at {n}", "porte du boss à {n}", "puerta del jefe con {n}", "porta del boss da {n}", "boss kapısı {n} ile" } },
            { "u.rest",       new[] { "Lumi ruht sich kurz aus …", "Lumi takes a short rest …", "Lumi se repose un instant …", "Lumi descansa un momento …", "Lumi si riposa un attimo …", "Lumi biraz dinleniyor …" } },
            { "u.hit",        new[] { "Treffer! {n} / {m}", "Hit! {n} / {m}", "Touché ! {n} / {m}", "¡Golpe! {n} / {m}", "Colpito! {n} / {m}", "Vuruş! {n} / {m}" } },
            { "u.needMoons",  new[] { "Du brauchst {n} Mondsplitter (du hast {m}).", "You need {n} moon shards (you have {m}).", "Il te faut {n} éclats de lune (tu en as {m}).", "Necesitas {n} fragmentos lunares (tienes {m}).", "Ti servono {n} frammenti di luna (ne hai {m}).", "{n} ay parçası gerekiyor (sende {m} var)." } },
            { "u.lockedTag",  new[] { "verschlossen", "locked", "verrouillé", "cerrado", "chiuso", "kilitli" } },
            { "u.shop",       new[] { "Laden", "Shop", "Boutique", "Tienda", "Negozio", "Dükkan" } },
            { "u.shopSoon",   new[] { "Laden – kommt bald", "Shop – coming soon", "Boutique – bientôt", "Tienda – próximamente", "Negozio – in arrivo", "Dükkan – yakında" } },
        };
    }
}
