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
        maxQuality: 'Maximum quality',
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
        maxQuality: 'Höchste Qualität',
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
        $('maxHeight').value = config.MaxHeight;
        $('timeout').value = config.IdleTimeoutSeconds;
        image = config.ChannelImage || '';
        showImageState();

        const allowed = (config.BroadcasterUserIds || []).map(id => id.replaceAll('-', ''));
        $('users').replaceChildren(...users.filter(u => !u.Policy.IsAdministrator).map(user => {
            const label = document.createElement('label');
            label.className = 'checkboxContainer';
            const box = document.createElement('input', { is: 'emby-checkbox' });
            box.setAttribute('is', 'emby-checkbox');
            box.type = 'checkbox';
            box.value = user.Id;
            box.checked = allowed.includes(user.Id.replaceAll('-', ''));
            const name = document.createElement('span');
            name.textContent = user.Name;
            label.append(box, name);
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

    $('form').addEventListener('submit', async event => {
        event.preventDefault();
        Dashboard.showLoadingMsg();
        const config = await ApiClient.getPluginConfiguration(PLUGIN_ID);
        config.ChannelName = $('channelName').value.trim();
        config.ChannelImage = image;
        config.MaxHeight = Number($('maxHeight').value);
        config.IdleTimeoutSeconds = Number($('timeout').value) || 30;
        config.BroadcasterUserIds = [...$('users').querySelectorAll('input:checked')].map(box => box.value);
        const result = await ApiClient.updatePluginConfiguration(PLUGIN_ID, config);
        Dashboard.processPluginConfigurationUpdateResult(result);
    });
}
