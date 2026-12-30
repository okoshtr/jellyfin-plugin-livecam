const PLUGIN_ID = '7b0c7a52-3a1f-4f0a-9d2e-5c6b1a9e4d31';
const MAX_IMAGE_BYTES = 2 * 1024 * 1024;

const STRINGS = {
    en: {
        heading: 'LiveCam settings',
        openBroadcast: 'Open broadcast page',
        channelName: 'Channel name',
        channelImage: 'Channel image (PNG or JPEG, up to 2 MB)',
        customImage: 'A custom image is set.',
        defaultImage: 'The built-in image is used.',
        imageTooLarge: 'The image is larger than 2 MB.',
        resetImage: 'Use built-in image',
        allowRecording: 'Allow viewers to record broadcasts',
        recordingHint: 'The record button then works for users who have "Allow Live TV recording management" in their profile. Recordings are stored in the Jellyfin recordings folder until someone deletes them.',
        appHint: 'Broadcast page for broadcasters who are not administrators:',
        maxQuality: 'Maximum resolution',
        maxFps: 'Maximum frame rate',
        obs: 'Allow sending directly from OBS',
        obsHint: 'OBS then broadcasts without this website, without a virtual camera and without a virtual audio cable. Anyone who knows the address below can broadcast, so keep it to yourself. Press Save after changes.',
        obsUrl: 'Address for OBS (contains the secret key)',
        obsSteps: 'In OBS: Settings → Output → Output Mode “Advanced” → tab “Recording”.\nType: Custom Output (FFmpeg)\nFFmpeg Output Type: Output to URL\nFile path or URL: the address above\nContainer Format: mpegts\nMuxer Settings: method=POST chunked_post=1 auth_type=basic\nVideo Encoder: an H.264 encoder (libx264, h264_qsv, h264_nvenc or h264_amf)\nKeyframe interval: twice the frame rate (60 at 30 fps)\nAudio Encoder: aac\n“Start Recording” starts the broadcast, “Stop Recording” ends it.',
        obsNewKey: 'New key (the old address stops working)',
        maxBroadcasts: 'Broadcasts at the same time',
        maxBroadcastsHint: 'Each gets its own Live TV channel. Every broadcast costs server power and the viewers’ bandwidth.',
        encoder: 'Video encoder',
        encoderAuto: 'Automatic (graphics card if possible)',
        encoderHint: 'Automatic tries NVIDIA, Intel and AMD in this order. If a graphics card does not work, the CPU is used; the broadcast page shows which one is active.',
        timeout: 'End a broadcast after this many seconds without data',
        broadcasters: 'Who may broadcast',
        broadcastersHint: 'Administrators always may. Other users selected here are accepted by the server, but Jellyfin shows plugin pages to administrators only, so they have no broadcast page yet.',
        viewersHint: 'Watching: every user with Live TV access can watch a running broadcast.',
        save: 'Save'
    },
    de: {
        heading: 'LiveCam-Einstellungen',
        openBroadcast: 'Sendeseite öffnen',
        channelName: 'Kanalname',
        channelImage: 'Kanalbild (PNG oder JPEG, bis 2 MB)',
        customImage: 'Ein eigenes Bild ist gesetzt.',
        defaultImage: 'Das mitgelieferte Bild wird verwendet.',
        imageTooLarge: 'Das Bild ist größer als 2 MB.',
        resetImage: 'Mitgeliefertes Bild verwenden',
        allowRecording: 'Zuschauer dürfen Sendungen aufnehmen',
        recordingHint: 'Der Aufnahmeknopf funktioniert dann für Nutzer, die in ihrem Profil „Live-TV-Aufnahmen verwalten“ dürfen. Aufnahmen bleiben im Aufnahmeordner von Jellyfin, bis sie jemand löscht.',
        appHint: 'Sendeseite für Sender, die keine Administratoren sind:',
        maxQuality: 'Höchste Auflösung',
        maxFps: 'Höchste Bildrate',
        obs: 'Senden direkt aus OBS erlauben',
        obsHint: 'OBS sendet dann ohne diese Webseite, ohne virtuelle Kamera und ohne virtuelles Audiokabel. Wer die Adresse unten kennt, kann senden, also behalte sie für dich. Nach Änderungen auf Speichern drücken.',
        obsUrl: 'Adresse für OBS (enthält den geheimen Schlüssel)',
        obsSteps: 'In OBS: Einstellungen → Ausgabe → Ausgabemodus „Erweitert“ → Reiter „Aufnahme“.\nTyp: Benutzerdefinierte Ausgabe (FFmpeg)\nFFmpeg-Ausgabetyp: Ausgabe an URL\nDateipfad oder URL: die Adresse oben\nContainerformat: mpegts\nMuxer-Einstellungen: method=POST chunked_post=1 auth_type=basic\nVideo-Encoder: ein H.264-Encoder (libx264, h264_qsv, h264_nvenc oder h264_amf)\nKeyframe-Intervall: doppelte Bildrate (60 bei 30 FPS)\nAudio-Encoder: aac\n„Aufnahme starten“ beginnt die Sendung, „Aufnahme beenden“ beendet sie.',
        obsNewKey: 'Neuer Schlüssel (die alte Adresse gilt dann nicht mehr)',
        maxBroadcasts: 'Gleichzeitige Sendungen',
        maxBroadcastsHint: 'Jede bekommt einen eigenen Sender unter Live-TV. Jede Sendung kostet Rechenleistung auf dem Server und Bandbreite.',
        encoder: 'Video-Encoder',
        encoderAuto: 'Automatisch (Grafikkarte, falls möglich)',
        encoderHint: 'Automatisch probiert NVIDIA, Intel und AMD in dieser Reihenfolge. Funktioniert keine Grafikkarte, wird die CPU benutzt; die Sendeseite zeigt, was aktiv ist.',
        timeout: 'Sendung nach so vielen Sekunden ohne Daten beenden',
        broadcasters: 'Wer senden darf',
        broadcastersHint: 'Administratoren dürfen immer. Hier ausgewählte andere Nutzer akzeptiert der Server, Jellyfin zeigt Plugin-Seiten aber nur Administratoren, sie haben also noch keine Sendeseite.',
        viewersHint: 'Zuschauen: Jeder Nutzer mit Live-TV-Zugriff kann eine laufende Sendung ansehen.',
        save: 'Speichern'
    }
};

function t(key) {
    const lang = (document.documentElement.lang || navigator.language || 'en').toLowerCase().startsWith('de') ? 'de' : 'en';
    return STRINGS[lang][key];
}

function readBase64(file) {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(String(reader.result).split(',')[1] || '');
        reader.onerror = () => reject(reader.error);
        reader.readAsDataURL(file);
    });
}

export default function (view) {
    const $ = id => view.querySelector(`[data-id="${id}"]`);
    let image = '';
    let obsKey = '';

    const newKey = () => Array.from(crypto.getRandomValues(new Uint8Array(24)), b => b.toString(16).padStart(2, '0')).join('');

    // The key travels as HTTP basic authentication, so it is not part of the address the server sees.
    const showObs = () => {
        $('obsDetails').hidden = !$('obs').checked;
        if ($('obs').checked) {
            obsKey ||= newKey();
            const url = new URL(ApiClient.getUrl('LiveCam/Obs'), location.href);
            url.username = 'obs';
            url.password = obsKey;
            $('obsUrl').value = url.href;
        }
    };

    const showImageState = () => { $('imageState').textContent = t(image ? 'customImage' : 'defaultImage'); };

    view.addEventListener('viewshow', async () => {
        view.querySelectorAll('[data-t]').forEach(el => { el.textContent = t(el.dataset.t); });
        view.querySelectorAll('[data-t-label]').forEach(el => {
            if (el.setLabel) el.setLabel(t(el.dataset.tLabel));
        });
        Dashboard.showLoadingMsg();
        const [config, users] = await Promise.all([
            ApiClient.getPluginConfiguration(PLUGIN_ID),
            ApiClient.getUsers()
        ]);
        $('channelName').value = config.ChannelName;
        $('maxHeight').value = config.MaxResolution;
        $('maxFps').value = config.MaxFps;
        $('maxBroadcasts').value = config.MaxBroadcasts;
        $('allowRecording').checked = config.AllowRecording;
        $('appLink').href = $('appLink').textContent = new URL(ApiClient.getUrl('LiveCam/App'), location.href).href;
        $('encoder').value = config.EncoderMode || (config.VideoEncoder !== 'software' && config.VideoEncoder) || 'auto';
        $('timeout').value = config.IdleTimeoutSeconds;
        $('obs').checked = config.AllowObs;
        obsKey = config.ObsKey || '';
        showObs();
        image = config.ChannelImage || '';
        showImageState();

        const allowed = (config.BroadcasterUserIds || []).map(id => id.replaceAll('-', ''));
        $('users').replaceChildren(...users.filter(u => !u.Policy.IsAdministrator).map(user => {
            const label = document.createElement('label');
            // Jellyfin's custom element polyfill only upgrades elements created from markup.
            label.innerHTML = '<input is="emby-checkbox" type="checkbox" /><span></span>';
            const box = label.querySelector('input');
            box.value = user.Id;
            box.checked = allowed.includes(user.Id.replaceAll('-', ''));
            label.querySelector('span').textContent = user.Name;
            return label;
        }));
        Dashboard.hideLoadingMsg();
    });

    $('channelImage').addEventListener('change', async event => {
        const file = event.target.files[0];
        if (!file) return;
        if (file.size > MAX_IMAGE_BYTES) {
            Dashboard.alert(t('imageTooLarge'));
            event.target.value = '';
            return;
        }
        image = await readBase64(file);
        showImageState();
    });

    $('resetImage').addEventListener('click', () => {
        image = '';
        $('channelImage').value = '';
        showImageState();
    });

    $('obs').addEventListener('change', showObs);
    $('obsNewKey').addEventListener('click', () => {
        obsKey = newKey();
        showObs();
    });

    $('form').addEventListener('submit', async event => {
        event.preventDefault();
        Dashboard.showLoadingMsg();
        const config = await ApiClient.getPluginConfiguration(PLUGIN_ID);
        config.ChannelName = $('channelName').value.trim();
        config.ChannelImage = image;
        config.MaxResolution = Number($('maxHeight').value);
        config.MaxFps = Number($('maxFps').value);
        config.MaxBroadcasts = Number($('maxBroadcasts').value);
        config.AllowRecording = $('allowRecording').checked;
        config.EncoderMode = $('encoder').value;
        config.AllowObs = $('obs').checked;
        config.ObsKey = obsKey;
        config.IdleTimeoutSeconds = Number($('timeout').value) || 30;
        config.BroadcasterUserIds = [...$('users').querySelectorAll('input:checked')].map(box => box.value);
        const result = await ApiClient.updatePluginConfiguration(PLUGIN_ID, config);
        Dashboard.processPluginConfigurationUpdateResult(result);
    });
}
