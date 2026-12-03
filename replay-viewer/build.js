// Costruisce il visualizzatore in un unico file HTML (script inclusi), apribile anche offline con doppio clic.
// Uso: node build.js   →   dist/vexillum-replay.html (file autonomo) e dist/page.html (frammento per la pubblicazione web)
const fs = require('fs');
const path = require('path');

const src = (f) => fs.readFileSync(path.join(__dirname, 'src', f), 'utf8');
const inline = (code) => '<script>\n' + code.replace(/<\/script/gi, '<\\/script') + '\n</script>';

let page = src('app.html')
  .replace('<!--REPLAY_JS-->', () => inline(src('replay.js')))
  .replace('<!--VIEWER_JS-->', () => inline(src('viewer.js')));
fs.mkdirSync(path.join(__dirname, 'dist'), { recursive: true });
// La versione web apre subito il replay di esempio pubblicato accanto alla pagina
fs.writeFileSync(path.join(__dirname, 'dist', 'page.html'), page.replace('<!--AUTOLOAD-->', '<script>window.VEXILLUM_AUTOLOAD = "sample";' + (process.env.VEXILLUM_SAMPLES ? ' window.VEXILLUM_SAMPLES = ' + process.env.VEXILLUM_SAMPLES + ';' : '') + '</script>'));

// Versione autonoma: documento completo in modalità standard
const head = page.slice(0, page.indexOf('<header>'));
const body = page.slice(page.indexOf('<header>'));
const standalone = '<!doctype html>\n<html lang="it">\n<head>\n<meta charset="utf-8">\n' +
  '<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">\n' +
  head + '</head>\n<body>\n' + body + '</body>\n</html>\n';
fs.writeFileSync(path.join(__dirname, 'dist', 'vexillum-replay.html'), standalone);
console.log('Scritti dist/vexillum-replay.html (' + standalone.length + ' byte) e dist/page.html');
