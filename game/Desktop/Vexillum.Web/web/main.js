// Versione da file unico (Vexillum-offline.html): i file del gioco arrivano già in memoria come blob
const files = window.VEXILLUM_FILES || null;
const { dotnet } = await import(files ? files['dotnet.js'] : './framework/dotnet.js');

const canvas = document.getElementById('canvas');
const status = document.getElementById('status');
const bar = document.getElementById('bar');
const loader = document.getElementById('loader');

canvas.addEventListener('contextmenu', e => e.preventDefault());
canvas.addEventListener('mousedown', () => canvas.focus());
// Tasti del gioco che il browser userebbe per sé (scorrimento, aiuto, ricerca)
window.addEventListener('keydown', e => {
    if (['F1','F2','F3','F4','F5','F6','F7','F8','F9','F10','F12','Tab',' ','ArrowUp','ArrowDown','ArrowLeft','ArrowRight','PageUp','PageDown','Home','End','Backspace'].includes(e.key) || (e.ctrlKey && /^[0-9a-z]$/i.test(e.key)))
        e.preventDefault();
}, { capture: true });

// Senza WebGL il gioco non può disegnare: meglio dirlo subito
if (!document.createElement('canvas').getContext('webgl')) {
    status.textContent = 'Questo browser non ha la grafica 3D (WebGL) attiva: il gioco non può partire.';
    throw new Error('WebGL non disponibile');
}

const w = Math.max(960, window.innerWidth), h = Math.max(600, window.innerHeight);
let loaded = 0;
let builder = dotnet;
if (files) builder = builder.withResourceLoader((type, name, defaultUri) => {
    const key = String(defaultUri || name).split('/').pop().split('?')[0];
    return files[key] || files[name] || defaultUri;
});
const { getAssemblyExports, getConfig, runMain, setModuleImports } = await builder
    .withModuleConfig({
        canvas,
        onDownloadResourceProgress: (done, total) => {
            loaded = done;
            const pct = total ? Math.round(done * 100 / total) : 0;
            bar.style.width = pct + '%';
            status.textContent = 'Caricamento ' + done + ' / ' + total + ' file';
        }
    })
    .create();

status.textContent = 'Avvio del gioco…';
// Impostazioni del gioco nello storage del browser (se disponibile)
setModuleImports('main.js', {
    loadSettings: () => { try { return localStorage.getItem('vexillum.impostazioni') || ''; } catch (e) { return ''; } },
    saveSettings: t => { try { localStorage.setItem('vexillum.impostazioni', t); } catch (e) { } }
});
const exports = await getAssemblyExports(getConfig().mainAssemblyName);
const host = exports.Vexillum.Web.WebHost;
dotnet.instance.Module['canvas'] = canvas;
await runMain(getConfig().mainAssemblyName, ['--size', w + 'x' + h]);
loader.hidden = true;
canvas.focus();

// Tempo medio di calcolo di un fotogramma (ms), per controllare le prestazioni dalla console
let avg = 0;
function frame() {
    const t0 = performance.now();
    const ok = host.Frame();
    avg = avg * 0.95 + (performance.now() - t0) * 0.05;
    window.vexillumFrameMs = avg;
    if (!ok) {
        const err = host.Error();
        loader.hidden = false;
        bar.style.width = '0';
        status.textContent = err ? 'Errore: ' + err : 'Partita chiusa. Ricarica la pagina per ricominciare.';
        return;
    }
    requestAnimationFrame(frame);
}
requestAnimationFrame(frame);
