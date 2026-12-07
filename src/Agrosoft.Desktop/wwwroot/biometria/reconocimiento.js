// Reconocimiento biométrico (rostro, voz o postura) con los modelos de Teachable Machine de models/.
// La ventana de escritorio llama a iniciar("rostro" | "voz" | "postura") y recibe por postMessage:
//   { "tipo": "ok", "usuario": "<clase reconocida>" }   o   { "tipo": "error", "mensaje": "<texto>" }
// El reconocimiento solo identifica a la persona; el inicio de sesión lo sigue haciendo la API.

const CONFIG = {
    // Solo estas clases pueden reconocerse. Deben llamarse IGUAL que en Teachable Machine.
    usuarios: ["Maicol Laverde", "Jhenedy Chavarro", "Paula Rios", "Yonatan Gomez", "Cesar Palma"],
    umbral: 0.92,        // confianza mínima para rostro y postura
    frames: 25,          // cuadros seguidos que deben coincidir
    umbralVoz: 0.95,     // confianza mínima para voz
    aciertosVoz: 2,      // veces seguidas que debe reconocer la palabra
    tiempoMax: 20000     // 20 s máximo por intento
};

const vista = document.getElementById("vista");
const estado = t => document.getElementById("estado").textContent = t;
const frame = () => new Promise(r => requestAnimationFrame(r));
const mejor = lista => [...lista].sort((a, b) => b.probability - a.probability)[0];
const esUsuario = clase => CONFIG.usuarios.includes((clase || "").trim());
const base = location.href.substring(0, location.href.lastIndexOf("/") + 1);
let ocupado = false;

// Repite la predicción hasta que la misma persona salga "frames" veces seguidas.
async function confirmar(predecir) {
    const inicio = performance.now();
    let ultimo = null, n = 0;
    while (performance.now() - inicio < CONFIG.tiempoMax) {
        const p = await predecir();
        estado(`${p.className.trim()}: ${(p.probability * 100).toFixed(0)} %`);
        const valido = p.probability >= CONFIG.umbral && esUsuario(p.className);
        n = valido && p.className === ultimo ? n + 1 : (valido ? 1 : 0);
        ultimo = valido ? p.className : null;
        if (n >= CONFIG.frames) return ultimo.trim();
        await frame();
    }
    throw new Error("No se reconoció a ningún usuario autorizado.");
}

async function rostro() {
    estado("Cargando modelo de rostro...");
    const modelo = await tmImage.load(base + "models/rostro/model.json", base + "models/rostro/metadata.json");
    const cam = new tmImage.Webcam(320, 320, true);
    await cam.setup(); await cam.play();
    vista.replaceChildren(cam.canvas);
    try {
        return await confirmar(async () => { cam.update(); return mejor(await modelo.predict(cam.canvas)); });
    } finally { cam.stop(); vista.textContent = "📷"; }
}

async function voz() {
    estado("Cargando modelo de voz...");
    const r = speechCommands.create("BROWSER_FFT", undefined,
        base + "models/voz/model.json", base + "models/voz/metadata.json");
    await r.ensureModelLoaded();
    const etiquetas = r.wordLabels();
    vista.textContent = "🎤";
    estado("Di tu palabra de acceso");

    return new Promise((resolve, reject) => {
        let aciertos = 0, ultimaVez = 0;
        const reloj = setTimeout(() => {
            r.stopListening(); vista.textContent = "📷";
            reject(new Error("No se reconoció la voz de ningún usuario autorizado."));
        }, CONFIG.tiempoMax);

        r.listen(res => {
            const s = Array.from(res.scores);
            const i = s.indexOf(Math.max(...s));
            const clase = etiquetas[i];
            estado(`${clase}: ${(s[i] * 100).toFixed(0)} %`);

            if (esUsuario(clase) && s[i] >= CONFIG.umbralVoz) {
                const ahora = performance.now();
                // Los aciertos deben ser seguidos (menos de 1,5 s entre uno y otro).
                aciertos = (ahora - ultimaVez < 1500) ? aciertos + 1 : 1;
                ultimaVez = ahora;
                if (aciertos >= CONFIG.aciertosVoz) {
                    clearTimeout(reloj); r.stopListening(); vista.textContent = "📷";
                    resolve(clase.trim());
                }
            } else if (s[i] >= 0.75) {
                aciertos = 0; // escuchó otra cosa: reinicia el conteo
            }
        }, { probabilityThreshold: 0.75, overlapFactor: 0.5, invokeCallbackOnNoiseAndUnknown: true });
    });
}

async function postura() {
    estado("Cargando modelo de postura...");
    const modelo = await tmPose.load(base + "models/postura/model.json", base + "models/postura/metadata.json");
    const cam = new tmPose.Webcam(320, 320, true);
    await cam.setup(); await cam.play();
    const lienzo = document.createElement("canvas");
    lienzo.width = 320; lienzo.height = 320;
    const ctx = lienzo.getContext("2d");
    vista.replaceChildren(lienzo);
    try {
        return await confirmar(async () => {
            cam.update();
            const { pose, posenetOutput } = await modelo.estimatePose(cam.canvas);
            ctx.drawImage(cam.canvas, 0, 0);
            if (pose) { tmPose.drawKeypoints(pose.keypoints, 0.5, ctx); tmPose.drawSkeleton(pose.keypoints, 0.5, ctx); }
            return mejor(await modelo.predict(posenetOutput));
        });
    } finally { cam.stop(); vista.textContent = "📷"; }
}

// Punto de entrada: lo llama la ventana de escritorio.
async function iniciar(modo) {
    if (ocupado) return;
    ocupado = true;
    try {
        if (typeof tf === "undefined") throw new Error("No se pudieron cargar las librerías de reconocimiento. Revisa la conexión a internet.");
        const metodos = { rostro, voz, postura };
        if (!metodos[modo]) throw new Error("Método de reconocimiento no válido.");
        const usuario = await metodos[modo]();
        estado("✅ Reconocido: " + usuario);
        enviar({ tipo: "ok", usuario });
    } catch (e) {
        const mensaje = e && e.name === "NotAllowedError"
            ? "No hay permiso para usar la cámara o el micrófono."
            : (e && e.name === "NotFoundError" ? "No se encontró la cámara o el micrófono." : (e && e.message) || "Error desconocido.");
        estado("❌ " + mensaje);
        enviar({ tipo: "error", mensaje });
    } finally {
        ocupado = false;
    }
}

function enviar(mensaje) {
    if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage(JSON.stringify(mensaje));
}
