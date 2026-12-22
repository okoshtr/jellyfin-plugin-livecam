// Runs the broadcast page outside the Jellyfin web client, using the sign-in the web client
// stored in this browser for the same address.

const TEXT = {
    en: 'Sign in to Jellyfin in this browser first (tick "Remember me"), then reload this page.',
    de: 'Melde dich zuerst in diesem Browser bei Jellyfin an (mit „Angemeldet bleiben“) und lade diese Seite neu.'
};

function storedTokens(serverId) {
    try {
        const servers = JSON.parse(localStorage.getItem('jellyfin_credentials')).Servers;
        return servers.filter(s => s.Id === serverId && s.AccessToken).map(s => s.AccessToken);
    } catch {
        return [];
    }
}

export async function start(base) {
    const lang = navigator.language.toLowerCase().startsWith('de') ? 'de' : 'en';
    document.documentElement.lang = lang;

    const info = await (await fetch(`${base}/System/Info/Public`)).json();
    const [token] = storedTokens(info.Id);
    const valid = token && (await fetch(`${base}/Users/Me`, { headers: { Authorization: `MediaBrowser Token="${token}"` } })).ok;
    if (!valid) {
        const note = document.getElementById('lc-signin');
        const link = Object.assign(document.createElement('a'), { href: `${base}/web/`, textContent: 'Jellyfin' });
        note.append(TEXT[lang], document.createElement('br'), link);
        note.hidden = false;
        return;
    }

    window.ApiClient = { accessToken: () => token, getUrl: path => `${base}/${path}` };

    const root = document.getElementById('lc-root');
    root.innerHTML = await (await fetch(`${base}/LiveCam/App/form.html`)).text(); // Our own static file.
    const view = root.firstElementChild;
    const controller = await import(`${base}/LiveCam/App/broadcast.js`);
    controller.default(view);
    view.dispatchEvent(new CustomEvent('viewshow'));
}
