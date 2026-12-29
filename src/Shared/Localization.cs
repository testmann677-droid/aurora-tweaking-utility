using System.Globalization;
using System.IO;

namespace AuroraShared;

/// <summary>Languages for the app and the setup. English is the fallback.</summary>
public static class Loc
{
    public static readonly (string Code, string Name)[] Languages =
    {
        ("en", "English"),
        ("de", "Deutsch"),
        ("fr", "Français"),
        ("it", "Italiano"),
        ("es", "Español"),
        ("ru", "Русский"),
    };

    private static readonly string[] Columns = { "en", "de", "fr", "it", "es", "ru" };

    // key, English, German, French, Italian, Spanish, Russian
    private static readonly string[][] Rows =
    {
        new[] { "nav.home", "Home", "Start", "Accueil", "Home", "Inicio", "Главная" },
        new[] { "nav.quick", "Quick Setup", "Schnell-Setup", "Réglage rapide", "Setup rapido", "Ajuste rápido", "Быстрая настройка" },
        new[] { "nav.general", "General", "Allgemein", "Général", "Generale", "General", "Общие" },
        new[] { "nav.debloat", "Debloat", "Bereinigen", "Débloquer", "Pulizia", "Limpieza", "Очистка" },
        new[] { "nav.cleaning", "Cleaning", "Reinigung", "Nettoyage", "Pulizia disco", "Limpieza disco", "Чистка" },
        new[] { "nav.network", "Network", "Netzwerk", "Réseau", "Rete", "Red", "Сеть" },
        new[] { "nav.advanced", "Advanced", "Erweitert", "Avancé", "Avanzate", "Avanzado", "Дополнительно" },
        new[] { "nav.performance", "Performance", "Leistung", "Performances", "Prestazioni", "Rendimiento", "Производительность" },
        new[] { "nav.settings", "Settings", "Einstellungen", "Paramètres", "Impostazioni", "Ajustes", "Настройки" },
        new[] { "section.optimizations", "Optimizations", "Optimierungen", "Optimisations", "Ottimizzazioni", "Optimizaciones", "Оптимизация" },
        new[] { "section.monitoring", "Monitoring", "Überwachung", "Surveillance", "Monitoraggio", "Supervisión", "Мониторинг" },
        new[] { "section.app", "App", "App", "Application", "App", "App", "Приложение" },
        new[] { "common.apply", "Apply", "Anwenden", "Appliquer", "Applica", "Aplicar", "Применить" },
        new[] { "common.revert", "Revert", "Zurücksetzen", "Annuler", "Annulla", "Revertir", "Отменить" },
        new[] { "common.cancel", "Cancel", "Abbrechen", "Annuler", "Annulla", "Cancelar", "Отмена" },
        new[] { "common.close", "Close", "Schließen", "Fermer", "Chiudi", "Cerrar", "Закрыть" },
        new[] { "common.delete", "Delete", "Löschen", "Supprimer", "Elimina", "Eliminar", "Удалить" },
        new[] { "common.open", "Open", "Öffnen", "Ouvrir", "Apri", "Abrir", "Открыть" },
        new[] { "common.optimize", "Optimize", "Optimieren", "Optimiser", "Ottimizza", "Optimizar", "Оптимизировать" },
        new[] { "common.rescan", "Rescan", "Neu prüfen", "Relancer", "Ripeti", "Volver a analizar", "Повторить" },
        new[] { "common.showTweaks", "Show tweaks", "Einstellungen zeigen", "Voir les réglages", "Mostra impostazioni", "Ver ajustes", "Показать настройки" },
        new[] { "common.hideTweaks", "Hide tweaks", "Einstellungen ausblenden", "Masquer les réglages", "Nascondi impostazioni", "Ocultar ajustes", "Скрыть настройки" },
        new[] { "common.on", "On", "An", "Activé", "Attivo", "Sí", "Вкл" },
        new[] { "common.off", "Off", "Aus", "Désactivé", "Spento", "No", "Выкл" },
        new[] { "common.working", "Working…", "Arbeitet…", "En cours…", "In corso…", "Trabajando…", "Работает…" },
        new[] { "common.notApplied", "Not applied", "Nicht angewendet", "Non appliqué", "Non applicato", "No aplicado", "Не применено" },
        new[] { "common.applied", "Applied", "Angewendet", "Appliqué", "Applicato", "Aplicado", "Применено" },
        new[] { "common.restartNeeded", "Restart needed", "Neustart nötig", "Redémarrage requis", "Riavvio necessario", "Reinicio necesario", "Нужна перезагрузка" },
        new[] { "edition.basic", "Basic", "Basic", "Basic", "Basic", "Basic", "Basic" },
        new[] { "edition.advanced", "Advanced", "Advanced", "Advanced", "Advanced", "Advanced", "Advanced" },
        new[] { "edition.premium", "Premium", "Premium", "Premium", "Premium", "Premium", "Premium" },
        new[] { "edition.basicProgress", "{0}/{1} basic tweaks applied", "{0}/{1} Basic-Anpassungen angewendet", "{0}/{1} réglages Basic appliqués", "{0}/{1} impostazioni Basic applicate", "{0}/{1} ajustes Basic aplicados", "{0}/{1} настроек Basic применено" },
        new[] { "edition.progress", "{0}/{1} tweaks applied", "{0}/{1} Anpassungen angewendet", "{0}/{1} réglages appliqués", "{0}/{1} impostazioni applicate", "{0}/{1} ajustes aplicados", "{0}/{1} настроек применено" },
        new[] { "edition.basicPermanent", "Your first 10 tweaks are yours for good. You cannot swap them for others.", "Deine ersten 10 Anpassungen bleiben für immer deine. Du kannst sie nicht gegen andere tauschen.", "Vos 10 premiers réglages restent les vôtres. Vous ne pouvez pas les échanger contre d'autres.", "Le tue prime 10 impostazioni sono tue per sempre. Non puoi scambiarle con altre.", "Tus primeros 10 ajustes son tuyos para siempre. No puedes cambiarlos por otros.", "Первые 10 настроек остаются вашими навсегда. Их нельзя заменить на другие." },
        new[] { "edition.basicLimit", "Basic tweak limit reached. Your 10 chosen tweaks are yours for good.", "Basic-Limit erreicht. Deine 10 gewählten Anpassungen bleiben für immer deine.", "Limite Basic atteinte. Vos 10 réglages choisis restent les vôtres.", "Limite Basic raggiunto. Le tue 10 impostazioni scelte sono tue per sempre.", "Límite Basic alcanzado. Tus 10 ajustes elegidos son tuyos para siempre.", "Достигнут лимит Basic. Ваши 10 настроек остаются вашими навсегда." },
        new[] { "edition.advancedLimit", "Advanced limit reached. Revert a tweak before you apply another.", "Advanced-Limit erreicht. Setze eine Anpassung zurück, bevor du eine neue anwendest.", "Limite Advanced atteinte. Annulez un réglage avant d'en appliquer un autre.", "Limite Advanced raggiunto. Annulla un'impostazione prima di applicarne un'altra.", "Límite Advanced alcanzado. Revierte un ajuste antes de aplicar otro.", "Достигнут лимит Advanced. Отмените настройку, прежде чем применить другую." },
        new[] { "lock.locked", "Locked", "Gesperrt", "Verrouillé", "Bloccato", "Bloqueado", "Закрыто" },
        new[] { "lock.quick", "Quick Setup is locked", "Schnell-Setup ist gesperrt", "Le réglage rapide est verrouillé", "Il setup rapido è bloccato", "El ajuste rápido está bloqueado", "Быстрая настройка заблокирована" },
        new[] { "lock.quickBody", "Quick Setup comes with Advanced and Premium.", "Schnell-Setup gibt es in Advanced und Premium.", "Le réglage rapide est inclus dans Advanced et Premium.", "Il setup rapido è incluso in Advanced e Premium.", "El ajuste rápido viene con Advanced y Premium.", "Быстрая настройка входит в Advanced и Premium." },
        new[] { "lock.debloat", "Debloat is locked", "Bereinigen ist gesperrt", "Le déblocage est verrouillé", "La pulizia è bloccata", "La limpieza está bloqueada", "Очистка заблокирована" },
        new[] { "lock.debloatBody", "Debloat comes with Advanced and Premium.", "Bereinigen gibt es in Advanced und Premium.", "Le déblocage est inclus dans Advanced et Premium.", "La pulizia è inclusa in Advanced e Premium.", "La limpieza viene con Advanced y Premium.", "Очистка входит в Advanced и Premium." },
        new[] { "filter.all", "All tweaks", "Alle", "Tous", "Tutte", "Todos", "Все" },
        new[] { "filter.fps", "FPS boost", "FPS-Boost", "Gain FPS", "Boost FPS", "Impulso FPS", "Прирост FPS" },
        new[] { "filter.latency", "Latency", "Latenz", "Latence", "Latenza", "Latencia", "Задержка" },
        new[] { "filter.ping", "Ping", "Ping", "Ping", "Ping", "Ping", "Пинг" },
        new[] { "boost.fps", "Est. +{0}% FPS", "Gesch. +{0}% FPS", "Est. +{0}% FPS", "Stima +{0}% FPS", "Est. +{0}% FPS", "Оценка +{0}% FPS" },
        new[] { "boost.latency", "Est. −{0} ms latency", "Gesch. −{0} ms Latenz", "Est. −{0} ms de latence", "Stima −{0} ms di latenza", "Est. −{0} ms de latencia", "Оценка −{0} мс задержки" },
        new[] { "boost.ping", "Est. −{0} ms ping", "Gesch. −{0} ms Ping", "Est. −{0} ms de ping", "Stima −{0} ms di ping", "Est. −{0} ms de ping", "Оценка −{0} мс пинга" },
        new[] { "quick.value", "PC value: {0}€", "PC-Wert: {0}€", "Valeur du PC : {0}€", "Valore del PC: {0}€", "Valor del PC: {0}€", "Ценность ПК: {0}€" },
        new[] { "quick.newValue", "New PC value: {0}€ · saved {1}€", "Neuer PC-Wert: {0}€ · gespart {1}€", "Nouvelle valeur : {0}€ · économisé {1}€", "Nuovo valore: {0}€ · risparmiati {1}€", "Nuevo valor: {0}€ · ahorrados {1}€", "Новая ценность: {0}€ · выгода {1}€" },
        new[] { "quick.estimates", "Prices and benchmark scores are estimates, as of December 2026.", "Preise und Benchmark-Werte sind Schätzungen, Stand Dezember 2026.", "Les prix et scores de référence sont des estimations, en date de décembre 2026.", "Prezzi e punteggi di riferimento sono stime, aggiornate a dicembre 2026.", "Precios y puntuaciones son estimaciones, a diciembre de 2026.", "Цены и результаты тестов — оценки на декабрь 2026 года." },
        new[] { "quick.behaves", "behaves like {0}", "verhält sich wie {0}", "se comporte comme {0}", "si comporta come {0}", "se comporta como {0}", "ведёт себя как {0}" },
        new[] { "quick.behavesAbout", "behaves like about {0}", "verhält sich etwa wie {0}", "se comporte à peu près comme {0}", "si comporta quasi come {0}", "se comporta casi como {0}", "ведёт себя примерно как {0}" },
        new[] { "quick.saved", "+{0}€ saved", "+{0}€ gespart", "+{0}€ économisés", "+{0}€ risparmiati", "+{0}€ ahorrados", "+{0}€ выгода" },
        new[] { "quick.fromTweaks", "+{0} from tweaks", "+{0} durch Anpassungen", "+{0} grâce aux réglages", "+{0} dalle ottimizzazioni", "+{0} por ajustes", "+{0} от настроек" },
        new[] { "quick.scanning", "Scanning your PC…", "PC wird geprüft…", "Analyse du PC…", "Analisi del PC…", "Analizando el PC…", "Проверка ПК…" },
        new[] { "quick.scanFailed", "Scan failed. Try Rescan.", "Prüfung fehlgeschlagen. Versuche Neu prüfen.", "Analyse échouée. Relancez.", "Analisi fallita. Riprova.", "Análisis fallido. Prueba de nuevo.", "Проверка не удалась. Повторите." },
        new[] { "quick.score", "PC score {0} → {1} / 10", "PC-Wertung {0} → {1} / 10", "Score du PC {0} → {1} / 10", "Punteggio PC {0} → {1} / 10", "Puntuación del PC {0} → {1} / 10", "Оценка ПК {0} → {1} / 10" },
        new[] { "quick.scoreOnly", "PC score {0} / 10", "PC-Wertung {0} / 10", "Score du PC {0} / 10", "Punteggio PC {0} / 10", "Puntuación del PC {0} / 10", "Оценка ПК {0} / 10" },
        new[] { "quick.safe", "Safe", "Sicher", "Sûr", "Sicuro", "Seguro", "Безопасный" },
        new[] { "quick.moderate", "Moderate", "Mittel", "Modéré", "Medio", "Moderado", "Средний" },
        new[] { "quick.maximum", "Maximum", "Maximal", "Maximum", "Massimo", "Máximo", "Максимум" },
        new[] { "quick.set", "{0} set · {1} of {2} tweaks on", "{0} gesetzt · {1} von {2} Anpassungen an", "{0} appliqué · {1} réglages sur {2} actifs", "{0} applicato · {1} impostazioni su {2} attive", "{0} aplicado · {1} de {2} ajustes activos", "{0} набор · включено {1} из {2}" },
        new[] { "quick.tweaksOn", "{0} tweaks on", "{0} Anpassungen an", "{0} réglages actifs", "{0} impostazioni attive", "{0} ajustes activos", "{0} настроек включено" },
        new[] { "quick.ofOn", "of {0} on", "von {0} an", "sur {0} actifs", "su {0} attive", "de {0} activos", "из {0} включено" },
        new[] { "clean.subtitle", "Uninstall apps with their leftovers, and find the folders and files that fill your drive.", "Apps mit Resten entfernen und Ordner finden, die die Festplatte füllen.", "Désinstallez des applications avec leurs restes et trouvez les dossiers qui remplissent le disque.", "Disinstalla app con i residui e trova le cartelle che riempiono il disco.", "Desinstala apps con sus restos y encuentra las carpetas que llenan el disco.", "Удаляйте приложения с остатками и находите папки, которые занимают диск." },
        new[] { "clean.uninstaller", "App uninstaller", "App-Deinstaller", "Désinstalleur", "Disinstallatore app", "Desinstalador de apps", "Удаление приложений" },
        new[] { "clean.openUninstaller", "Open app uninstaller", "App-Deinstaller öffnen", "Ouvrir le désinstalleur", "Apri disinstallatore", "Abrir desinstalador", "Открыть удаление приложений" },
        new[] { "clean.disk", "Disk space", "Speicherplatz", "Espace disque", "Spazio su disco", "Espacio en disco", "Место на диске" },
        new[] { "clean.choose", "Choose folder", "Ordner wählen", "Choisir un dossier", "Scegli cartella", "Elegir carpeta", "Выбрать папку" },
        new[] { "clean.scan", "Scan drive", "Laufwerk prüfen", "Analyser", "Analizza", "Analizar", "Сканировать" },
        new[] { "clean.legend", "Red = Windows system files. Do not remove.", "Rot = Windows-Systemdateien. Nicht entfernen.", "Rouge = fichiers système Windows. Ne pas supprimer.", "Rosso = file di sistema Windows. Non rimuovere.", "Rojo = archivos del sistema Windows. No quitar.", "Красный = системные файлы Windows. Не удалять." },
        new[] { "clean.doNotRemove", "Do not remove", "Nicht entfernen", "Ne pas supprimer", "Non rimuovere", "No quitar", "Не удалять" },
        new[] { "clean.noScan", "No scan yet. Largest folders first; files of 40 MB or more are listed. Type a drive or folder and press Scan drive.", "Noch keine Prüfung. Größte Ordner zuerst; Dateien ab 40 MB werden gelistet. Laufwerk oder Ordner eingeben und Laufwerk prüfen drücken.", "Aucune analyse. Dossiers les plus lourds d'abord ; les fichiers de 40 Mo ou plus sont listés. Entrez un lecteur ou un dossier puis Analysez.", "Nessuna analisi. Cartelle più grandi prima; i file da 40 MB o più sono elencati. Scrivi un'unità o cartella e premi Analizza.", "Sin análisis. Carpetas más grandes primero; se listan archivos de 40 MB o más. Escribe una unidad o carpeta y pulsa Analizar.", "Проверки ещё не было. Сначала самые большие папки; файлы от 40 МБ тоже в списке. Введите диск или папку и нажмите Сканировать." },
        new[] { "clean.scanned", "Scanned {0} folders in {1} s", "{0} Ordner in {1} s geprüft", "{0} dossiers analysés en {1} s", "{0} cartelle analizzate in {1} s", "{0} carpetas analizadas en {1} s", "Проверено папок: {0} за {1} с" },
        new[] { "clean.found", "{0} found · {1} large files", "{0} gefunden · {1} große Dateien", "{0} trouvés · {1} gros fichiers", "{0} trovati · {1} file grandi", "{0} encontrados · {1} archivos grandes", "Найдено {0} · крупных файлов: {1}" },
        new[] { "clean.scanning", "Scanning…", "Prüfung läuft…", "Analyse…", "Analisi…", "Analizando…", "Сканирование…" },
        new[] { "clean.failed", "Scan failed. Check the folder and try again.", "Prüfung fehlgeschlagen. Prüfe den Ordner und versuche es erneut.", "Analyse échouée. Vérifiez le dossier et réessayez.", "Analisi fallita. Controlla la cartella e riprova.", "Análisis fallido. Revisa la carpeta e inténtalo de nuevo.", "Проверка не удалась. Проверьте папку и повторите." },
        new[] { "settings.subtitle", "Choose the language for Aurora.", "Wähle die Sprache für Aurora.", "Choisissez la langue d'Aurora.", "Scegli la lingua di Aurora.", "Elige el idioma de Aurora.", "Выберите язык Aurora." },
        new[] { "settings.language", "Language", "Sprache", "Langue", "Lingua", "Idioma", "Язык" },
        new[] { "settings.updates", "Updates", "Updates", "Mises à jour", "Aggiornamenti", "Actualizaciones", "Обновления" },
        new[] { "settings.autoUpdater", "Auto updater", "Auto-Updater", "Mise à jour auto", "Aggiornamento automatico", "Actualización automática", "Автообновление" },
        new[] { "settings.autoUpdaterHint", "Check for a new version when Aurora starts.", "Prüft beim Start von Aurora auf eine neue Version.", "Vérifie une nouvelle version au démarrage d'Aurora.", "Controlla una nuova versione all'avvio di Aurora.", "Busca una versión nueva al iniciar Aurora.", "Проверяет новую версию при запуске Aurora." },
        new[] { "home.createRestore", "Create restore point", "Wiederherstellungspunkt erstellen", "Créer un point de restauration", "Crea punto di ripristino", "Crear punto de restauración", "Создать точку восстановления" },
        new[] { "setup.title", "Aurora Tweaking Utility Setup", "Aurora Tweaking Utility Setup", "Installation d'Aurora Tweaking Utility", "Setup di Aurora Tweaking Utility", "Instalador de Aurora Tweaking Utility", "Установка Aurora Tweaking Utility" },
        new[] { "setup.welcomeSubtitle", "Tweaking Utility", "Tweaking Utility", "Tweaking Utility", "Tweaking Utility", "Tweaking Utility", "Tweaking Utility" },
        new[] { "setup.updateInPlace", "Ready to update in place", "Bereit für die Aktualisierung", "Prêt pour la mise à jour", "Pronto per l'aggiornamento", "Listo para actualizar", "Готово к обновлению" },
        new[] { "setup.chooseLanguage", "Choose your language", "Wähle deine Sprache", "Choisissez votre langue", "Scegli la lingua", "Elige tu idioma", "Выберите язык" },
        new[] { "setup.folder", "Installation folder", "Installationsordner", "Dossier d'installation", "Cartella di installazione", "Carpeta de instalación", "Папка установки" },
        new[] { "setup.browse", "Browse", "Durchsuchen", "Parcourir", "Sfoglia", "Examinar", "Обзор" },
        new[] { "setup.install", "Install", "Installieren", "Installer", "Installa", "Instalar", "Установить" },
        new[] { "setup.update", "Update", "Aktualisieren", "Mettre à jour", "Aggiorna", "Actualizar", "Обновить" },
        new[] { "setup.installing", "Installing Aurora...", "Aurora wird installiert...", "Installation d'Aurora...", "Installazione di Aurora...", "Instalando Aurora...", "Установка Aurora..." },
        new[] { "setup.updating", "Updating Aurora...", "Aurora wird aktualisiert...", "Mise à jour d'Aurora...", "Aggiornamento di Aurora...", "Actualizando Aurora...", "Обновление Aurora..." },
        new[] { "setup.ready", "Aurora is ready", "Aurora ist bereit", "Aurora est prêt", "Aurora è pronta", "Aurora está listo", "Aurora готова" },
        new[] { "setup.upToDate", "Aurora is up to date", "Aurora ist aktuell", "Aurora est à jour", "Aurora è aggiornata", "Aurora está actualizado", "Aurora обновлена" },
        new[] { "setup.installed", "Aurora Tweaking Utility {0} is installed on this PC.", "Aurora Tweaking Utility {0} ist auf diesem PC installiert.", "Aurora Tweaking Utility {0} est installé sur ce PC.", "Aurora Tweaking Utility {0} è installata su questo PC.", "Aurora Tweaking Utility {0} está instalado en este PC.", "Aurora Tweaking Utility {0} установлена на этот ПК." },
        new[] { "setup.open", "Open Aurora", "Aurora öffnen", "Ouvrir Aurora", "Apri Aurora", "Abrir Aurora", "Открыть Aurora" },
        new[] { "setup.congrats", "Congratulations on acquiring Aurora Tweaks {0}", "Glückwunsch zu Aurora Tweaks {0}", "Félicitations pour l'acquisition d'Aurora Tweaks {0}", "Congratulazioni per Aurora Tweaks {0}", "Enhorabuena por adquirir Aurora Tweaks {0}", "Поздравляем с приобретением Aurora Tweaks {0}" },
        new[] { "setup.congratsBody", "Your copy updates in place. Your applied tweaks stay.", "Deine Kopie wird direkt aktualisiert. Deine angewendeten Anpassungen bleiben.", "Votre copie est mise à jour sur place. Vos réglages appliqués restent.", "La tua copia viene aggiornata sul posto. Le impostazioni applicate restano.", "Tu copia se actualiza en el sitio. Tus ajustes aplicados se mantienen.", "Ваша копия обновится на месте. Применённые настройки сохранятся." },
        new[] { "setup.continue", "Continue", "Weiter", "Continuer", "Continua", "Continuar", "Продолжить" },
        new[] { "setup.errorTitle", "Setup could not finish", "Setup konnte nicht abschließen", "L'installation n'a pas pu finir", "Il setup non è riuscito", "El instalador no pudo terminar", "Установка не завершена" },
    };

    private static string _code = "en";

    public static event Action? Changed;

    public static string Code => _code;

    public static string LanguageFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "AuroraTweakingUtility",
        "language.txt");

    public static void Load()
    {
        try
        {
            if (File.Exists(LanguageFile))
            {
                var saved = File.ReadAllText(LanguageFile).Trim();
                if (Languages.Any(l => l.Code == saved))
                {
                    _code = saved;
                }
            }
        }
        catch
        {
            // Keep English when the file cannot be read.
        }
    }

    public static void SetLanguage(string code, bool save = true)
    {
        if (!Languages.Any(l => l.Code == code))
        {
            return;
        }

        _code = code;
        if (save)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LanguageFile)!);
                File.WriteAllText(LanguageFile, code);
            }
            catch
            {
                // The language still applies for this session.
            }
        }

        Changed?.Invoke();
    }

    public static string T(string key, string fallback)
    {
        var column = Array.IndexOf(Columns, _code);
        if (column < 0)
        {
            column = 0;
        }

        foreach (var row in Rows)
        {
            if (row[0] == key)
            {
                return row[column + 1];
            }
        }

        return fallback;
    }

    public static string F(string key, string fallback, params object[] args) =>
        string.Format(CultureInfo.InvariantCulture, T(key, fallback), args);
}
