// Reconocimiento biométrico (rostro, voz o postura).
//
// Hay DOS formas de reconocer a una persona, y conviven:
//  1) Los 5 integrantes del equipo: modelos de Teachable Machine de models/ (clasificadores cerrados, NO se tocan).
//  2) Personas nuevas que se registran desde la app: se capturan "embeddings" (vectores numéricos) de su rostro,
//     postura y voz, y al ingresar se comparan con los guardados. No hace falta reentrenar ningún modelo.
//
// La ventana de escritorio llama a:
//   iniciar("rostro" | "voz" | "postura", plantillas)  → { "tipo": "ok", "usuario": "<clase o correo reconocido>" }
//   registrar("rostro" | "voz" | "postura")            → { "tipo": "registro", "muestras": [[...], ...] }
//   y en caso de fallo en ambas                        → { "tipo": "error", "mensaje": "<texto>" }
// `plantillas` = { "<correo>": { nombre, muestras: { rostro: [[..]], postura: [[..]], voz: [[..]] } } }
// El reconocimiento solo identifica a la persona; el inicio de sesión lo sigue haciendo la API.

const CONFIG = {
    // Solo estas clases de Teachable Machine pueden reconocerse. Deben llamarse IGUAL que en Teachable Machine.
    usuarios: ["Maicol Laverde", "Jhenedy Chavarro", "Paula Rios", "Yonatan Gomez", "Cesar Palma"],
    umbral: 0.92,        // confianza mínima para rostro y postura
    frames: 25,          // cuadros seguidos que deben coincidir
    umbralVoz: 0.95,     // confianza mínima para voz
    aciertosVoz: 2,      // veces seguidas que debe reconocer la palabra
    tiempoMax: 20000,    // 20 s máximo por intento

    // --- Personas registradas en la app (embeddings) ---
    distanciaRostro: 0.45,   // distancia euclídea máxima entre descriptores de rostro (face-api: 0.6 es el límite "misma persona")
    distanciaPostura: 0.20,  // distancia máxima entre vectores de postura normalizados por el ancho de hombros
    similitudVoz: 0.90,      // similitud coseno mínima entre embeddings de voz
    framesNuevos: 8,         // cuadros seguidos que deben coincidir (rostro y postura)
    aciertosVozNuevos: 2,    // coincidencias de voz seguidas
    muestrasRegistro: { rostro: 8, postura: 8, voz: 6 },
    tiempoRegistro: 45000    // 45 s máximo para capturar las muestras
};

const vista = document.getElementById("vista");
const estado = t => document.getElementById("estado").textContent = t;
const frame = () => new Promise(r => requestAnimationFrame(r));
const espera = ms => new Promise(r => setTimeout(r, ms));
const mejor = lista => [...lista].sort((a, b) => b.probability - a.probability)[0];
const esUsuario = clase => CONFIG.usuarios.includes((clase || "").trim());
const base = location.href.substring(0, location.href.lastIndexOf("/") + 1);
let ocupado = false;
let plantillas = {};   // personas registradas en la app (las manda la ventana de escritorio)

// ---------- Utilidades de comparación ----------

const distanciaEuclidea = (a, b) => Math.sqrt(a.reduce((s, v, i) => s + (v - b[i]) ** 2, 0));
const similitudCoseno = (a, b) => {
    let punto = 0, na = 0, nb = 0;
    for (let i = 0; i < a.length; i++) { punto += a[i] * b[i]; na += a[i] * a[i]; nb += b[i] * b[i]; }
    return punto / (Math.sqrt(na * nb) || 1);
};

const hayPlantillas = forma => Object.values(plantillas).some(p => ((p.muestras || {})[forma] || []).length);

// Busca la persona registrada cuya muestra se parece más al vector. `puntaje` mayor = mejor.
// Devuelve { persona, nombre, valido } o null si no hay plantillas de esa forma.
function buscarPersona(forma, vector) {
    let mejorPersona = null;
    for (const [persona, datos] of Object.entries(plantillas)) {
        for (const muestra of (datos.muestras || {})[forma] || []) {
            if (muestra.length !== vector.length) continue;
            const puntaje = forma === "voz" ? similitudCoseno(vector, muestra) : -distanciaEuclidea(vector, muestra);
            if (!mejorPersona || puntaje > mejorPersona.puntaje) mejorPersona = { persona, nombre: datos.nombre || persona, puntaje };
        }
    }
    if (!mejorPersona) return null;
    const umbral = forma === "voz" ? CONFIG.similitudVoz
        : -(forma === "rostro" ? CONFIG.distanciaRostro : CONFIG.distanciaPostura);
    mejorPersona.valido = mejorPersona.puntaje >= umbral;
    return mejorPersona;
}

// ---------- Rostro: descriptores de face-api (se carga solo cuando hace falta) ----------

// face-api vive en un marco oculto (rostro-aislado.html) para no chocar con el TensorFlow de Teachable Machine.
let faceListo = null, marcoRostro = null;

// Ninguna espera de face-api es indefinida: si no responde, se muestra un error en vez de congelarse.
function conLimite(promesa, ms) {
    let reloj;
    const limite = new Promise((_, no) => reloj = setTimeout(() => {
        marcoRostro?.remove(); marcoRostro = null; faceListo = null; // "Reintentar" empieza de cero
        no(new Error("El reconocimiento de rostro no respondió. Pulsa Reintentar."));
    }, ms));
    return Promise.race([promesa, limite]).finally(() => clearTimeout(reloj));
}

function cargarFaceApi() {
    faceListo ??= conLimite((async () => {
        marcoRostro = document.createElement("iframe");
        marcoRostro.style.cssText = "position:fixed;width:1px;height:1px;opacity:0;border:0";
        await new Promise((ok, no) => {
            marcoRostro.onload = ok; marcoRostro.onerror = no;
            marcoRostro.src = base + "rostro-aislado.html";
            document.body.appendChild(marcoRostro);
        });
        await marcoRostro.contentWindow.preparar();
    })(), 60000).catch(e => { faceListo = null; throw e; });
    return faceListo;
}

// Vector de 128 números del rostro que aparece en el lienzo (o null si no se ve ninguna cara).
async function descriptorRostro(lienzo) {
    await cargarFaceApi();
    return conLimite(marcoRostro.contentWindow.describir(lienzo), 20000);
}

// ---------- Postura: puntos clave de PoseNet, normalizados ----------

// Nariz, ojos, orejas y hombros (índices 0-6 de PoseNet), centrados en el cuello y divididos por el ancho de hombros:
// así no depende de qué tan cerca o dónde esté la persona. Devuelve null si no se ven bien.
function vectorPostura(pose) {
    if (!pose) return null;
    const k = pose.keypoints.slice(0, 7);
    if (k.some(p => p.score < 0.4)) return null;
    const izq = k[5].position, der = k[6].position;
    const ancho = Math.hypot(izq.x - der.x, izq.y - der.y);
    if (ancho < 20) return null; // demasiado lejos o de perfil
    const cx = (izq.x + der.x) / 2, cy = (izq.y + der.y) / 2;
    return k.flatMap(p => [(p.position.x - cx) / ancho, (p.position.y - cy) / ancho]);
}

// ---------- Voz: embedding de la penúltima capa del modelo de voz ----------

let vozModelo = null;
async function cargarVoz() {
    if (!vozModelo) {
        const r = speechCommands.create("BROWSER_FFT", undefined, base + "models/voz/model.json", base + "models/voz/metadata.json");
        await r.ensureModelLoaded();
        let extractor = null; // si falla, solo se desactiva la voz de personas nuevas; los 5 del equipo siguen igual
        try {
            const m = r.model;
            extractor = tf.model({ inputs: m.inputs, outputs: m.layers[m.layers.length - 2].output });
        } catch (e) { console.warn("Sin embeddings de voz:", e); }
        vozModelo = { reconocedor: r, extractor, etiquetas: r.wordLabels(), forma: r.modelInputShape().slice(1) };
    }
    return vozModelo;
}

function embeddingVoz(vm, espectrograma) {
    return tf.tidy(() => {
        const entrada = tf.tensor(espectrograma.data).reshape([1, ...vm.forma]);
        return Array.from(vm.extractor.predict(entrada).dataSync());
    });
}

const esRuido = etiqueta => /ruido|noise|background/i.test(etiqueta || "");

// ---------- Reconocimiento (ingreso) ----------

// Repite la predicción hasta que la misma persona salga "frames" veces seguidas.
// predecir() devuelve { className, probability } (Teachable Machine) o { className, probability, forzado: true, frames, mostrar }
// cuando la persona se reconoció por embeddings (en ese caso no se exige umbral ni estar en CONFIG.usuarios).
async function confirmar(predecir) {
    const inicio = performance.now();
    let ultimo = null, n = 0;
    while (performance.now() - inicio < CONFIG.tiempoMax) {
        const p = await predecir();
        estado(p.forzado ? `Identificando: ${p.mostrar}` : `${p.className.trim()}: ${(p.probability * 100).toFixed(0)} %`);
        const valido = p.forzado || (p.probability >= CONFIG.umbral && esUsuario(p.className));
        n = valido && p.className === ultimo ? n + 1 : (valido ? 1 : 0);
        ultimo = valido ? p.className : null;
        if (n >= (p.forzado ? p.frames : CONFIG.frames)) return ultimo.trim();
        await frame();
    }
    throw new Error("No se reconoció a ningún usuario autorizado.");
}

// Resultado de comparar con las personas registradas en la app, o null si no coincide con ninguna.
function comoNuevo(coincidencia) {
    return coincidencia && coincidencia.valido
        ? { className: coincidencia.persona, probability: 1, forzado: true, frames: CONFIG.framesNuevos, mostrar: coincidencia.nombre }
        : null;
}

async function rostro() {
    const conNuevos = hayPlantillas("rostro");
    estado("Cargando modelo de rostro...");
    const modelo = await tmImage.load(base + "models/rostro/model.json", base + "models/rostro/metadata.json");
    if (conNuevos) await cargarFaceApi();
    const cam = new tmImage.Webcam(320, 320, true);
    await cam.setup(); await cam.play();
    vista.replaceChildren(cam.canvas);
    try {
        return await confirmar(async () => {
            cam.update();
            if (conNuevos) {
                const d = await descriptorRostro(cam.canvas);
                const nuevo = d && comoNuevo(buscarPersona("rostro", d));
                if (nuevo) return nuevo;
            }
            return mejor(await modelo.predict(cam.canvas));
        });
    } finally { cam.stop(); vista.textContent = "📷"; }
}

async function voz() {
    estado("Cargando modelo de voz...");
    const vm = await cargarVoz();
    const conNuevos = hayPlantillas("voz") && vm.extractor !== null;
    const r = vm.reconocedor;
    const etiquetas = vm.etiquetas;
    vista.textContent = "🎤";
    estado("Di tu palabra de acceso");

    return new Promise((resolve, reject) => {
        let aciertos = 0, ultimaVez = 0, ultimaPersona = null;
        const terminar = () => { clearTimeout(reloj); r.stopListening(); vista.textContent = "📷"; };
        const reloj = setTimeout(() => {
            r.stopListening(); vista.textContent = "📷";
            reject(new Error("No se reconoció la voz de ningún usuario autorizado."));
        }, CONFIG.tiempoMax);

        r.listen(res => {
            const s = Array.from(res.scores);
            const i = s.indexOf(Math.max(...s));
            const clase = etiquetas[i];
            estado(`${clase}: ${(s[i] * 100).toFixed(0)} %`);

            // 1) Personas registradas en la app: se compara el embedding de lo que acaba de decir.
            let persona = null, esNuevo = false;
            if (conNuevos && !esRuido(clase) && res.spectrogram) {
                const c = buscarPersona("voz", embeddingVoz(vm, res.spectrogram));
                if (c && c.valido) { persona = c.persona; esNuevo = true; }
            }
            // 2) Los 5 del equipo: el modelo de Teachable Machine.
            if (!persona && esUsuario(clase) && s[i] >= CONFIG.umbralVoz) persona = clase.trim();

            if (persona) {
                const ahora = performance.now();
                // Los aciertos deben ser seguidos, de la misma persona (menos de 1,5 s entre uno y otro).
                aciertos = (persona === ultimaPersona && ahora - ultimaVez < 1500) ? aciertos + 1 : 1;
                ultimaVez = ahora;
                ultimaPersona = persona;
                if (aciertos >= (esNuevo ? CONFIG.aciertosVozNuevos : CONFIG.aciertosVoz)) { terminar(); resolve(persona); }
            } else if (s[i] >= 0.75) {
                aciertos = 0; // escuchó otra cosa: reinicia el conteo
            }
        }, { probabilityThreshold: 0.75, overlapFactor: 0.5, invokeCallbackOnNoiseAndUnknown: true, includeSpectrogram: true });
    });
}

async function postura() {
    const conNuevos = hayPlantillas("postura");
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
            if (conNuevos) {
                const v = vectorPostura(pose);
                const nuevo = v && comoNuevo(buscarPersona("postura", v));
                if (nuevo) return nuevo;
            }
            return mejor(await modelo.predict(posenetOutput));
        });
    } finally { cam.stop(); vista.textContent = "📷"; }
}

// ---------- Registro (captura de muestras de una persona nueva) ----------

async function cuentaRegresiva(texto, segundos) {
    for (let s = segundos; s > 0; s--) { estado(`${texto} (${s})`); await espera(1000); }
}

async function registrarRostro() {
    estado("Cargando reconocimiento de rostro...");
    await cargarFaceApi();
    const cam = new tmImage.Webcam(320, 320, true);
    await cam.setup(); await cam.play();
    vista.replaceChildren(cam.canvas);
    try {
        await cuentaRegresiva("Mira a la cámara con buena luz. Empezamos en", 3);
        const total = CONFIG.muestrasRegistro.rostro, muestras = [];
        const inicio = performance.now();
        while (muestras.length < total && performance.now() - inicio < CONFIG.tiempoRegistro) {
            cam.update();
            const d = await descriptorRostro(cam.canvas);
            if (d) {
                muestras.push(d);
                estado(`Capturando rostro ${muestras.length}/${total}. Gira un poco la cabeza.`);
                await espera(350); // que las muestras no sean idénticas entre sí
            } else {
                estado("No se ve tu rostro. Acércate y mira a la cámara.");
            }
            await frame();
        }
        if (muestras.length < total) throw new Error("No se pudo capturar tu rostro. Revisa la luz y vuelve a intentarlo.");
        return muestras;
    } finally { cam.stop(); vista.textContent = "📷"; }
}

async function registrarPostura() {
    estado("Cargando modelo de postura...");
    const modelo = await tmPose.load(base + "models/postura/model.json", base + "models/postura/metadata.json");
    const cam = new tmPose.Webcam(320, 320, true);
    await cam.setup(); await cam.play();
    const lienzo = document.createElement("canvas");
    lienzo.width = 320; lienzo.height = 320;
    const ctx = lienzo.getContext("2d");
    vista.replaceChildren(lienzo);
    try {
        await cuentaRegresiva("Siéntate o párate frente a la cámara, con cabeza y hombros visibles. Empezamos en", 4);
        const total = CONFIG.muestrasRegistro.postura, muestras = [];
        const inicio = performance.now();
        while (muestras.length < total && performance.now() - inicio < CONFIG.tiempoRegistro) {
            cam.update();
            const { pose } = await modelo.estimatePose(cam.canvas);
            ctx.drawImage(cam.canvas, 0, 0);
            if (pose) { tmPose.drawKeypoints(pose.keypoints, 0.5, ctx); tmPose.drawSkeleton(pose.keypoints, 0.5, ctx); }
            const v = vectorPostura(pose);
            if (v) {
                muestras.push(v);
                estado(`Capturando postura ${muestras.length}/${total}. Mantén tu postura de acceso.`);
                await espera(350);
            } else {
                estado("Que se vean tu cara y tus hombros completos.");
            }
            await frame();
        }
        if (muestras.length < total) throw new Error("No se pudo capturar tu postura. Aléjate un poco para que se vean tus hombros.");
        return muestras;
    } finally { cam.stop(); vista.textContent = "📷"; }
}

async function registrarVoz() {
    estado("Cargando modelo de voz...");
    const vm = await cargarVoz();
    if (!vm.extractor) throw new Error("Este equipo no pudo preparar el registro de voz.");
    const r = vm.reconocedor;
    vista.textContent = "🎤";
    const total = CONFIG.muestrasRegistro.voz;
    await cuentaRegresiva("Prepárate para decir tu palabra de acceso (siempre la misma, p. ej. «agrosoft»). Empezamos en", 3);
    estado(`Di tu palabra de acceso, varias veces (0/${total})`);

    return new Promise((resolve, reject) => {
        const muestras = [];
        const reloj = setTimeout(() => {
            r.stopListening(); vista.textContent = "📷";
            reject(new Error("No se escuchó tu voz. Habla más cerca del micrófono e inténtalo de nuevo."));
        }, CONFIG.tiempoRegistro);

        r.listen(res => {
            const s = Array.from(res.scores);
            const clase = vm.etiquetas[s.indexOf(Math.max(...s))];
            if (esRuido(clase) || !res.spectrogram) return; // solo cuenta cuando hay voz
            muestras.push(embeddingVoz(vm, res.spectrogram));
            estado(`Di tu palabra de acceso, varias veces (${muestras.length}/${total})`);
            if (muestras.length >= total) { clearTimeout(reloj); r.stopListening(); vista.textContent = "📷"; resolve(muestras); }
        }, { probabilityThreshold: 0, overlapFactor: 0.5, invokeCallbackOnNoiseAndUnknown: true, includeSpectrogram: true });
    });
}

// ---------- Puntos de entrada: los llama la ventana de escritorio ----------

function mensajeDeError(e) {
    return e && e.name === "NotAllowedError"
        ? "No hay permiso para usar la cámara o el micrófono."
        : (e && e.name === "NotFoundError" ? "No se encontró la cámara o el micrófono." : (e && e.message) || "Error desconocido.");
}

function revisarLibrerias() {
    if (typeof tf === "undefined") throw new Error("No se pudieron cargar las librerías de reconocimiento. Revisa la conexión a internet.");
}

async function iniciar(modo, listaPlantillas) {
    if (ocupado) return;
    ocupado = true;
    try {
        revisarLibrerias();
        plantillas = listaPlantillas && typeof listaPlantillas === "object" ? listaPlantillas : {};
        const metodos = { rostro, voz, postura };
        if (!metodos[modo]) throw new Error("Método de reconocimiento no válido.");
        const usuario = await metodos[modo]();
        estado("✅ Reconocido: " + ((plantillas[usuario] || {}).nombre || usuario));
        enviar({ tipo: "ok", usuario });
    } catch (e) {
        const mensaje = mensajeDeError(e);
        estado("❌ " + mensaje);
        enviar({ tipo: "error", mensaje });
    } finally {
        ocupado = false;
    }
}

async function registrar(modo) {
    if (ocupado) return;
    ocupado = true;
    try {
        revisarLibrerias();
        const metodos = { rostro: registrarRostro, voz: registrarVoz, postura: registrarPostura };
        if (!metodos[modo]) throw new Error("Método de registro no válido.");
        const muestras = await metodos[modo]();
        estado("✅ Registro capturado");
        enviar({ tipo: "registro", muestras });
    } catch (e) {
        const mensaje = mensajeDeError(e);
        estado("❌ " + mensaje);
        enviar({ tipo: "error", mensaje });
    } finally {
        ocupado = false;
    }
}

function enviar(mensaje) {
    if (window.chrome && window.chrome.webview) window.chrome.webview.postMessage(JSON.stringify(mensaje));
}
