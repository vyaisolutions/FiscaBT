const $ = id => document.getElementById(id);
const idiomaActual = () => localStorage.getItem("fisca_idioma") || "es";
const monedaActual = () => localStorage.getItem("fisca_moneda") || "MXN";
const money = n => (monedaActual() === "USD" ? "US$" : "$") + Number(n || 0).toLocaleString(idiomaActual() === "en" ? "en-US" : "es-MX", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const fechaCorta = iso => {
  if (!iso) return "-";
  const d = new Date(iso);
  if (isNaN(d)) return String(iso).slice(0, 10);
  const p2 = x => String(x).padStart(2, "0");
  return idiomaActual() === "en" ? `${p2(d.getMonth() + 1)}/${p2(d.getDate())}/${d.getFullYear()}` : `${p2(d.getDate())}/${p2(d.getMonth() + 1)}/${d.getFullYear()}`;
};
const I18N = {
  es: { dashboard: "Dashboard", clientes: "Clientes", facturas: "Facturas", guardar: "Guardar", buscar: "Buscar", filtrar: "Filtrar", limpiar: "Limpiar", alertas: "Alertas", equipo: "Equipo", busqueda: "Búsqueda global", empresa: "Mi Empresa", configuracion: "Configuración", contabilidad: "Contabilidad", logout: "Logout", cambiarPass: "Cambiar mi password", auditoria: "Auditoría", tema: "Tema Claro / Oscuro", actualizar: "Actualizar datos", instalar: "Instalar app", usuarios: "Usuarios", exportarRespaldo: "Exportar Respaldo Completo a Excel", guardarCliente: "Guardar cliente", crearFactura: "Crear factura" },
  en: { dashboard: "Dashboard", clientes: "Customers", facturas: "Invoices", guardar: "Save", buscar: "Search", filtrar: "Filter", limpiar: "Clear", alertas: "Alerts", equipo: "Team", busqueda: "Global search", empresa: "My Company", configuracion: "Settings", contabilidad: "Accounting", logout: "Logout", cambiarPass: "Change my password", auditoria: "Audit", tema: "Light / Dark theme", actualizar: "Refresh data", instalar: "Install app", usuarios: "Users", exportarRespaldo: "Export Full Backup to Excel", guardarCliente: "Save customer", crearFactura: "Create invoice" }
};
const t = k => (I18N[idiomaActual()] || I18N.es)[k] || (I18N.es[k] || k);
function aplicarIdioma() {
  document.documentElement.lang = idiomaActual();
  document.querySelectorAll("[data-i18n]").forEach(el => { el.textContent = t(el.dataset.i18n); });
}
let usuarioActual = null;
const isAdmin = () => usuarioActual?.rol === "Admin";
const isOperador = () => usuarioActual?.rol === "Operador";
const isSoloVer = () => usuarioActual?.rol === "Solo Ver";
const empresaActual = () => Number(localStorage.getItem("fisca_empresa") || "1");
const extraerItems = res => Array.isArray(res) ? res : (res.items || []);
window._cliPage = 1;
window._facPage = 1;
const TAM_PAGINA = 20;
async function actualizarSesionInfo() {
  try {
    const s = await api("/api/Auth/sesion");
    const h = Math.floor(s.expiraEnMinutos / 60), m = s.expiraEnMinutos % 60;
    $("sesionInfo").textContent = `Sesión expira en ${h}h ${m}m`;
  } catch { $("sesionInfo").textContent = ""; }
}
setInterval(() => { if (!$("appView").hidden) actualizarSesionInfo(); }, 60000);
let clientes = [];
let clientesVisiblesCache = [];

async function api(path, options = {}) {
  const res = await fetch(path, { ...options, credentials: "same-origin", headers: { "Content-Type": "application/json", ...(options.headers || {}) } });
  if (res.status === 401) { logout(); throw new Error("Sesión expirada, entra de nuevo"); }
  if (!res.ok) throw new Error((await res.text()) || ("Error " + res.status));
  return res.status === 204 ? null : res.json();
}
function traducirError(t) {
  const raw = String(t || "");
  const bajas = raw.toLowerCase();
  if (raw.trim().startsWith("{") || raw.includes("validation errors") || raw.includes("One or more")) return "Revisa los datos: falta un campo o tiene un formato incorrecto.";
  if (bajas.includes("failed to fetch") || bajas.includes("network")) return "No se pudo conectar con el servidor. Revisa tu conexión e inténtalo de nuevo.";
  if (raw.includes("401") || bajas.includes("unauthorized")) return "Tu sesión expiró o no tienes permiso. Vuelve a iniciar sesión.";
  if (raw.includes("403") || bajas.includes("forbidden")) return "No tienes permiso para hacer esa acción.";
  if (raw.includes("404")) return "No se encontró lo que buscabas.";
  if (raw.includes("500")) return "Hubo un error en el servidor. Inténtalo de nuevo en un momento.";
  if (/[ÃÂ]/.test(raw) && !raw.includes("á") && !raw.includes("é")) return "Ocurrió un error. Revisa los datos e inténtalo de nuevo.";
  return raw
    .replaceAll("The ", "El ").replaceAll(" field is required", " es obligatorio")
    .replaceAll("Bad Request", "Datos incorrectos").replaceAll("Unauthorized", "No autorizado")
    .replaceAll("Forbidden", "Sin permiso").replaceAll("Not Found", "No encontrado")
    .replaceAll("Internal Server Error", "Error del servidor");
}
function showMsg(t) {
  const msg = $("msg");
  const texto = traducirError(t);
  msg.textContent = texto || "";
  msg.classList.toggle("visible", !!texto);
  msg.setAttribute("role", "alert");
}

const MESES_COMPLETOS = ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"];
const MESES_CORTOS = ["Ene", "Feb", "Mar", "Abr", "May", "Jun", "Jul", "Ago", "Sep", "Oct", "Nov", "Dic"];
function cerrarMesAnio(excepto) {
  document.querySelectorAll("[data-mesanio] .ma-pop").forEach(p => { if (p !== excepto) p.hidden = true; });
}
function initMesAnio() {
  const hoy = new Date();
  const mesActual = hoy.getMonth() + 1;
  const anioActual = hoy.getFullYear();
  document.querySelectorAll("[data-mesanio]").forEach(cont => {
    const mesInput = cont.querySelectorAll("input[type=hidden]")[0];
    const anioInput = cont.querySelectorAll("input[type=hidden]")[1];
    if (!mesInput.value) mesInput.value = mesActual;
    if (!anioInput.value) anioInput.value = anioActual;
    const btnMes = cont.querySelector(".ma-mes-btn");
    const btnAnio = cont.querySelector(".ma-anio-btn");
    const popMes = cont.querySelector(".ma-pop-mes");
    const popAnio = cont.querySelector(".ma-pop-anio");
    function pintar() {
      btnMes.textContent = "Mes: " + MESES_COMPLETOS[Number(mesInput.value) - 1] + " ▼";
      btnAnio.textContent = "Año: " + anioInput.value + " ▼";
      popMes.querySelectorAll(".ma-mes-opt").forEach((b, i) => {
        b.classList.toggle("actual", i + 1 === mesActual && Number(anioInput.value) === anioActual);
        b.classList.toggle("seleccionado", i + 1 === Number(mesInput.value));
      });
      popAnio.querySelectorAll(".ma-anio-opt").forEach(b => b.classList.toggle("seleccionado", Number(b.dataset.anio) === Number(anioInput.value)));
    }
    popMes.innerHTML = MESES_CORTOS.map((m, i) => `<button type="button" class="ma-mes-opt" data-mes="${i + 1}">${m}</button>`).join("");
    let aniosHtml = "";
    for (let a = anioActual; a >= anioActual - 9; a--) aniosHtml += `<button type="button" class="ma-anio-opt" data-anio="${a}">${a}</button>`;
    popAnio.innerHTML = `<div class="ma-anios">${aniosHtml}</div><div class="ma-otro"><input type="number" class="ma-otro-input" placeholder="Otro año..."><button type="button" class="ma-otro-btn">Usar</button></div>`;
    popMes.querySelectorAll(".ma-mes-opt").forEach(b => b.addEventListener("click", () => { mesInput.value = b.dataset.mes; popMes.hidden = true; pintar(); }));
    popAnio.querySelectorAll(".ma-anio-opt").forEach(b => b.addEventListener("click", () => { anioInput.value = b.dataset.anio; popAnio.hidden = true; pintar(); }));
    const otroInput = popAnio.querySelector(".ma-otro-input");
    const usarOtro = () => { const v = Number(otroInput.value); if (v >= 1900 && v <= 2200) { anioInput.value = v; popAnio.hidden = true; pintar(); } };
    popAnio.querySelector(".ma-otro-btn").addEventListener("click", usarOtro);
    otroInput.addEventListener("keydown", e => { if (e.key === "Enter") { e.preventDefault(); usarOtro(); } });
    btnMes.addEventListener("click", e => { e.stopPropagation(); const abrir = popMes.hidden; cerrarMesAnio(); popMes.hidden = !abrir; });
    btnAnio.addEventListener("click", e => { e.stopPropagation(); const abrir = popAnio.hidden; cerrarMesAnio(); popAnio.hidden = !abrir; });
    cont.addEventListener("click", e => e.stopPropagation());
    cont._pintarMesAnio = pintar;
    pintar();
  });
  document.addEventListener("click", () => cerrarMesAnio());
}
window.resetMesAnio = id => { const c = $(id); if (c && c._pintarMesAnio) { const hoy = new Date(); c.querySelectorAll("input[type=hidden]")[0].value = hoy.getMonth() + 1; c.querySelectorAll("input[type=hidden]")[1].value = hoy.getFullYear(); c._pintarMesAnio(); } };
initMesAnio();
if (localStorage.getItem("fisca_tema") === "oscuro") document.documentElement.dataset.tema = "oscuro";
async function logout() {
  try { await fetch("/api/Auth/logout", { method: "POST", credentials: "same-origin" }); } catch { }
  usuarioActual = null;
  localStorage.removeItem("fisca_token"); localStorage.removeItem("fisca_rol"); localStorage.removeItem("fisca_user");
  mostrarLogin();
}

$("loginForm").addEventListener("submit", async e => {
  e.preventDefault(); $("loginError").textContent = "";
  try {
    const data = await fetch("/api/Auth/login", { method: "POST", credentials: "same-origin", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email: $("loginEmail").value, password: $("loginPassword").value }) }).then(async r => { if (!r.ok) throw new Error(await r.text()); return r.json(); });
    usuarioActual = data;
    await initApp();
  } catch (err) { $("loginError").textContent = err.message; }
});
$("logoutBtn").addEventListener("click", logout);
$("changePasswordBtn").addEventListener("click", async () => {
  const actual = prompt("Password actual:");
  if (!actual) return;
  const nuevo = prompt("Password nuevo (mínimo 8, una mayúscula y un número):");
  if (!nuevo) return;
  try {
    const cerrarTodas = confirm("¿Cerrar sesión en todos los dispositivos?");
    await api("/api/Auth/change-password", {
      method: "POST",
      body: JSON.stringify({ currentPassword: actual, newPassword: nuevo, cerrarTodasLasSesiones: cerrarTodas })
    });
    if (cerrarTodas) { await logout(); return; }
    showMsg("Password actualizado");
  } catch (err) { showMsg(err.message); }
});
$("backupDbBtn").addEventListener("click", async () => {
  try {
    const res = await fetch("/api/Admin/backup-db", { credentials: "same-origin" });
    if (!res.ok) throw new Error("No se pudo descargar el respaldo (" + res.status + ")");
    const blob = await res.blob();
    const link = document.createElement("a");
    link.href = URL.createObjectURL(blob);
    link.download = "fiscabt-respaldo.db";
    link.click();
    URL.revokeObjectURL(link.href);
  } catch (err) { showMsg(err.message); }
});
$("makeAdminBtn").addEventListener("click", async () => {
  try { const r = await api("/api/Auth/make-admin", { method: "POST", body: JSON.stringify({ email: $("makeAdminEmail").value }) }); showMsg(r.email + " ahora es Admin"); }
  catch (err) { showMsg(err.message); }
});

function mostrarLogin() {
  $("loginView").style.display = "grid";
  $("loginView").hidden = false;
  $("appView").style.display = "none";
  $("appView").hidden = true;
}
function mostrarDashboard() {
  $("loginView").style.display = "none";
  $("loginView").hidden = true;
  $("appView").style.display = "grid";
  $("appView").hidden = false;
}

async function initApp() {
  if (!usuarioActual) {
    const res = await fetch("/api/Auth/me", { credentials: "same-origin" });
    if (!res.ok) { mostrarLogin(); return; }
    usuarioActual = await res.json();
  }
  mostrarDashboard();
  $("userInfo").textContent = usuarioActual.nombre + " · " + usuarioActual.email + " · " + usuarioActual.rol;
  $("adminTools").style.display = isAdmin() ? "flex" : "none";
  $("adminTools").hidden = !isAdmin();
  $("backupDbBtn").hidden = !isAdmin();
  if (isOperador()) {
    $("exportarExcelBtn").hidden = true;
    $("descargarPdfBtn").hidden = true;
    $("clienteForm").hidden = true;
    $("facturaForm").hidden = true;
  }
  if (isSoloVer()) {
    $("clienteForm").hidden = true;
    $("facturaForm").hidden = true;
    $("gastoForm").hidden = true;
    $("exportarExcelBtn").hidden = true;
    $("exportarClientesBtn").hidden = true;
    $("descargarPdfBtn").hidden = true;
    $("backupDbBtn").hidden = true;
    $("respaldoCompletoBtn").hidden = true;
    $("borrarPruebaBtn").hidden = true;
    $("cargarPruebaBtn").hidden = true;
  }
  actualizarSesionInfo();
  try { await initRegional(); } catch { aplicarIdioma(); }
  $("auditoriaBtn").hidden = !isAdmin();
  document.querySelectorAll('#mainMenu .menu-btn[data-target="auditoriaPanel"], #mainMenu .menu-btn[data-target="respaldosPanel"], #mainMenu .menu-btn[data-target="configPanel"], #mainMenu .menu-btn[data-target="contaPanel"], #mainMenu .menu-btn[data-target="estadoPanel"], #mainMenu .menu-btn[data-target="resumenIAPanel"]').forEach(b => b.hidden = !isAdmin());
  $("borrarPruebaBtn").hidden = !isAdmin();
  $("cargarPruebaBtn").hidden = !isAdmin();
  if (location.hostname.includes("fiscabt-prod")) { $("cargarPruebaBtn").disabled = true; $("cargarPruebaBtn").textContent = "No disponible en Prod"; }
  $("usuariosBtn").hidden = !isAdmin();
  $("respaldoCompletoBtn").hidden = !isAdmin();
  $("empresaBtn").hidden = !isAdmin();
  $("apiKeysBtn").hidden = !isAdmin();
  restaurarFiltrosFacturas();
  await loadClientes();
  await Promise.all([loadDashboard(), loadReportes(), loadFacturas(), loadConciliacion(), loadGraficas(), loadAlertas(), loadCobro(), loadUrgente(), loadReporteMensual(), loadCotizaciones(), loadConceptos(), loadRecurrentes(), loadAgenda(), loadProveedores(), loadGastos(), loadProductos(), loadCuentas(), loadEmpresas(), loadNotificaciones(), loadResumenIACard()]);
}

const FILTROS_FACTURAS_KEY = "fisca_filtros_facturas";
function guardarFiltrosFacturas() {
  const f = { buscar: $("facturaBuscar").value, desde: $("facturaDesde").value, hasta: $("facturaHasta").value, clienteId: $("facturaClienteFiltro").value, montoMin: $("facturaMontoMin").value, estadoCobro: $("facturaEstadoFiltro").value, decision: $("facturaDecision").value, vencimiento: $("facturaVencimientoFiltro").value, mes: $("facturaMesFiltro").value };
  try { localStorage.setItem(FILTROS_FACTURAS_KEY, JSON.stringify(f)); } catch { }
}
function restaurarFiltrosFacturas() {
  try {
    const f = JSON.parse(localStorage.getItem(FILTROS_FACTURAS_KEY) || "{}");
    if (f.buscar) $("facturaBuscar").value = f.buscar;
    if (f.desde) $("facturaDesde").value = f.desde;
    if (f.hasta) $("facturaHasta").value = f.hasta;
    if (f.montoMin) $("facturaMontoMin").value = f.montoMin;
    if (f.estadoCobro) $("facturaEstadoFiltro").value = f.estadoCobro;
    if (f.decision) $("facturaDecision").value = f.decision;
    if (f.vencimiento) $("facturaVencimientoFiltro").value = f.vencimiento;
    if (f.mes) $("facturaMesFiltro").value = f.mes;
  } catch { }
}

async function loadDashboard() {
  let query = "";
  if (window._dashFiltroActivo) query = `?anio=${$("dashboardAnioNum").value}&mes=${Number($("dashboardMesNum").value)}`;
  const d = await api("/api/Reportes/dashboard" + query);
  $("dashboardCards").innerHTML = [["Total Facturado", money(d.totalFacturado)], ["Total Comisiones", money(d.totalComisiones)], ["Total Neto", money(d.totalNeto)], ["Antifraude Rechazadas", d.totalAntifraudeRechazadas]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  $("topClientesBody").innerHTML = d.topClientes.map(c => `<tr><td>${c.cliente}</td><td>${c.totalFacturas}</td><td>${money(c.totalFacturado)}</td></tr>`).join("") || `<tr><td colspan="3">Sin datos</td></tr>`;
  $("topClientesCards").innerHTML = d.topClientes.slice(0, 3).map((c, i) => `<div class="stat"><span>Top ${i + 1} · ${c.cliente}</span><b>${money(c.totalFacturado)}</b></div>`).join("");
  const conc = await api("/api/Conciliacion/reporte");
  const ultimas = conc.slice(-5).reverse();
  $("ultimasConciliacionesBody").innerHTML = ultimas.map(c => {
    const clase = c.estado === "CONCILIADA" ? "conciliada" : c.estado === "DIFERENCIA MONTO" ? "diferencia" : "faltante";
    return `<tr class="${clase}"><td>${c.folio}</td><td>${money(c.diferencia)}</td><td>${c.estado}</td></tr>`;
  }).join("") || `<tr><td colspan="3">Sin conciliaciones</td></tr>`;
}
function dibujarGrafica(canvasId, datos, campo, color) {
  const canvas = $(canvasId);
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const w = canvas.width, h = canvas.height;
  ctx.clearRect(0, 0, w, h);
  const max = Math.max(...datos.map(d => Number(d[campo] || 0)), 1);
  const base = h - 42, altoMax = h - 70;
  const ancho = Math.floor((w - 40) / Math.max(datos.length, 1));
  ctx.font = "11px Inter, sans-serif";
  datos.forEach((d, i) => {
    const valor = Number(d[campo] || 0);
    const alto = Math.max(2, (valor / max) * altoMax);
    const x = 20 + i * ancho + 8;
    ctx.fillStyle = color;
    ctx.fillRect(x, base - alto, ancho - 16, alto);
    ctx.fillStyle = "#0F2040";
    ctx.fillText(String(d.mes).padStart(2, "0") + "/" + d.anio, x, h - 22);
    ctx.fillText(money(valor), x, base - alto - 6);
  });
  ctx.strokeStyle = "#DFE6F2";
  ctx.beginPath(); ctx.moveTo(16, base); ctx.lineTo(w - 10, base); ctx.stroke();
}

function dibujarGraficaGrupo(canvasId, datos) {
  const canvas = $(canvasId);
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const w = canvas.width, h = canvas.height;
  ctx.clearRect(0, 0, w, h);
  const series = [["iva", "#F4A261", "IVA"], ["comisiones", "#00C2A8", "Comisiones"], ["neto", "#0F2040", "Neto"]];
  const max = Math.max(...datos.flatMap(d => series.map(([c]) => Number(d[c] || 0))), 1);
  const base = h - 42, altoMax = h - 80;
  const grupo = Math.floor((w - 40) / Math.max(datos.length, 1));
  const anchoBarra = Math.max(6, Math.floor(grupo / 4));
  ctx.font = "11px Inter, sans-serif";
  series.forEach(([c, color, label], si) => {
    ctx.fillStyle = color;
    ctx.fillRect(20 + si * 90, 8, 12, 12);
    ctx.fillStyle = "#0F2040";
    ctx.fillText(label, 36 + si * 90, 18);
  });
  datos.forEach((d, i) => {
    series.forEach(([c, color], si) => {
      const valor = Number(d[c] || 0);
      const alto = Math.max(2, (valor / max) * altoMax);
      const x = 20 + i * grupo + 6 + si * anchoBarra;
      ctx.fillStyle = color;
      ctx.fillRect(x, base - alto, anchoBarra - 2, alto);
    });
    ctx.fillStyle = "#0F2040";
    ctx.fillText(String(d.mes).padStart(2, "0") + "/" + d.anio, 20 + i * grupo + 6, h - 22);
  });
  ctx.strokeStyle = "#DFE6F2";
  ctx.beginPath(); ctx.moveTo(16, base); ctx.lineTo(w - 10, base); ctx.stroke();
}

function dibujarGraficaBarras(canvasId, datos, campoNombre, campoValor) {
  const canvas = $(canvasId);
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const w = canvas.width, h = canvas.height;
  ctx.clearRect(0, 0, w, h);
  const colores = ["#0F2040", "#00C2A8", "#F4A261", "#E63946", "#64748F", "#00A38E"];
  const top = datos.slice(0, 6);
  const max = Math.max(...top.map(d => Number(d[campoValor] || 0)), 1);
  const base = h - 42, altoMax = h - 70;
  const ancho = Math.floor((w - 40) / Math.max(top.length, 1));
  ctx.font = "11px Inter, sans-serif";
  top.forEach((d, i) => {
    const valor = Number(d[campoValor] || 0);
    const alto = Math.max(2, (valor / max) * altoMax);
    const x = 20 + i * ancho + 8;
    ctx.fillStyle = colores[i % colores.length];
    ctx.fillRect(x, base - alto, ancho - 16, alto);
    ctx.fillStyle = "#0F2040";
    ctx.fillText(String(d[campoNombre] || "").slice(0, 12), x, h - 22);
    ctx.fillText(money(valor), x, base - alto - 6);
  });
  ctx.strokeStyle = "#DFE6F2";
  ctx.beginPath(); ctx.moveTo(16, base); ctx.lineTo(w - 10, base); ctx.stroke();
}

function dibujarGraficaDoble(canvasId, datos) {
  const canvas = $(canvasId);
  if (!canvas) return;
  const ctx = canvas.getContext("2d");
  const w = canvas.width, h = canvas.height;
  ctx.clearRect(0, 0, w, h);
  const series = [["ingresos", "#0F2040", "Facturado"], ["cobrado", "#00C2A8", "Cobrado"]];
  const max = Math.max(...datos.flatMap(d => series.map(([c]) => Number(d[c] || 0))), 1);
  const base = h - 42, altoMax = h - 80;
  const grupo = Math.floor((w - 40) / Math.max(datos.length, 1));
  const anchoBarra = Math.max(6, Math.floor(grupo / 3));
  ctx.font = "11px Inter, sans-serif";
  series.forEach(([c, color, label], si) => {
    ctx.fillStyle = color;
    ctx.fillRect(20 + si * 110, 8, 12, 12);
    ctx.fillStyle = "#0F2040";
    ctx.fillText(label, 36 + si * 110, 18);
  });
  datos.forEach((d, i) => {
    series.forEach(([c, color], si) => {
      const valor = Number(d[c] || 0);
      const alto = Math.max(2, (valor / max) * altoMax);
      ctx.fillStyle = color;
      ctx.fillRect(20 + i * grupo + 6 + si * anchoBarra, base - alto, anchoBarra - 2, alto);
    });
    ctx.fillStyle = "#0F2040";
    ctx.fillText(String(d.mes).padStart(2, "0") + "/" + d.anio, 20 + i * grupo + 6, h - 22);
  });
  ctx.strokeStyle = "#DFE6F2";
  ctx.beginPath(); ctx.moveTo(16, base); ctx.lineTo(w - 10, base); ctx.stroke();
}
async function loadGraficas() {
  const datos = await api("/api/Reportes/graficas");
  dibujarGrafica("graficaIngresos", datos, "ingresos", "#0F2040");
  dibujarGraficaDoble("graficaFacturadoCobrado", datos);
  dibujarGraficaGrupo("graficaIvaNeto", datos);
  const gastos = await api("/api/Reportes/gastos-categoria");
  dibujarGraficaBarras("graficaGastos", gastos, "categoria", "total");
}
$("actualizarGraficasBtn").addEventListener("click", () => loadGraficas().catch(e => showMsg(e.message)));

async function loadAlertas() {
  const data = await api("/api/Notificaciones/alertas");
  $("alertasCount").textContent = data.total;
  $("alertasLista").innerHTML = data.alertas.map(a => `<div>${a.mensaje}</div>`).join("") || "<div>Sin alertas</div>";
  if (isAdmin()) {
    try {
      const pro = await api("/api/Alertas");
      $("alertasPro").hidden = false;
      $("alertasProLista").innerHTML = pro.alertas.map(a => `<div><b>[${a.tipo}]</b> ${a.mensaje}</div>`).join("") || "<div>Sin alertas avanzadas</div>";
      $("topDeudoresLista").innerHTML = pro.topDeudores.map(d => `<div>${d.nombre}: ${money(d.total)}</div>`).join("") || "<div>Sin datos</div>";
      $("topGastosLista").innerHTML = pro.topGastos.map(g => `<div>${g.nombre}: ${money(g.total)}</div>`).join("") || "<div>Sin datos</div>";
    } catch { $("alertasPro").hidden = true; }
  } else { $("alertasPro").hidden = true; }
}
$("exportarAlertasPdfBtn").addEventListener("click", async () => {
  try { await descargarArchivo("/api/Alertas/pdf", "alertas.pdf"); }
  catch (e) { showMsg(e.message); }
});
$("alertasBtn").addEventListener("click", async () => {
  const panel = $("alertasPanel");
  panel.hidden = !panel.hidden;
  if (!panel.hidden) { try { await loadAlertas(); } catch (e) { showMsg(e.message); } }
  const urg = $("urgenteCard");
  if (urg) { urg.hidden = false; urg.scrollIntoView({ behavior: "smooth", block: "start" }); }
});

$("crearOperadorBtn").addEventListener("click", async () => {
  try {
    const r = await api("/api/Auth/crear-operador", { method: "POST", body: JSON.stringify({ email: $("operadorEmail").value, password: $("operadorPassword").value, nombre: "" }) });
    showMsg("Operador creado: " + r.email);
    $("operadorEmail").value = ""; $("operadorPassword").value = "";
  } catch (err) { showMsg(err.message); }
});

$("probarTodoBtn").addEventListener("click", async () => {
  const cuadro = $("probarTodoCuadro");
  cuadro.hidden = false;
  cuadro.className = "detalle probando";
  cuadro.innerHTML = "<h3>Resultado de pruebas</h3><div class=\"res\">Probando... no cierres esta ventana</div>";
  const inicio = Date.now();
  const paginas = [
    ["Salud", () => api("/health").catch(() => api("/api/Reportes/resumen"))],
    ["Dashboard", loadDashboard], ["Reportes", loadReportes], ["Clientes", loadClientes],
    ["Facturas", loadFacturas], ["Conciliacion", loadConciliacion], ["Graficas", loadGraficas],
    ["Alertas", loadAlertas], ["Cobro", loadCobro], ["Urgente", loadUrgente], ["ReporteMensual", loadReporteMensual],
    ["Cotizaciones", loadCotizaciones], ["Conceptos", loadConceptos], ["Recurrentes", loadRecurrentes],
    ["Agenda", loadAgenda], ["Proveedores", loadProveedores], ["Gastos", loadGastos],
    ["Productos", loadProductos], ["Cuentas", loadCuentas], ["Notificaciones", loadNotificaciones]
  ];
  if (typeof isAdmin === "function" && isAdmin()) paginas.push(["Respaldos", loadRespaldos]);
  if (typeof isAdmin === "function" && isAdmin()) paginas.push(["Configuracion", loadConfig]);
  if (typeof isAdmin === "function" && isAdmin()) paginas.push(["Contabilidad", loadContabilidad]);
  if (typeof isAdmin === "function" && isAdmin()) paginas.push(["ResumenIA", loadResumenIA]);
  const esc = s => String(s || "").replace(/[&<>"']/g, c => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[c]));
  const fallos = [];
  for (const [nombre, cargar] of paginas) {
    try { await cargar(); }
    catch (e) { fallos.push(nombre + ": " + esc(e.message || "error")); }
  }
  const secciones = document.querySelectorAll("#appView section, #appView .card");
  secciones.forEach(s => { if (s.hidden) s.hidden = false; });
  const espera = Math.max(0, 5000 - (Date.now() - inicio));
  await new Promise(r => setTimeout(r, espera));
  cuadro.hidden = false;
  if (fallos.length === 0) {
    cuadro.className = "detalle ok";
    cuadro.innerHTML = "<h3>Resultado de pruebas</h3><div class=\"res\">Todo OK - " + paginas.length + " paginas probadas</div><button type=\"button\" class=\"primary\" onclick=\"document.getElementById('probarTodoCuadro').hidden=true\">Cerrar</button>";
  } else {
    cuadro.className = "detalle fallo";
    cuadro.innerHTML = "<h3>Resultado de pruebas</h3><div class=\"res\">Fallo en: " + fallos.map(f => "<div>" + f + "</div>").join("") + "</div><button type=\"button\" class=\"primary\" onclick=\"document.getElementById('probarTodoCuadro').hidden=true\">Cerrar</button>";
  }
});

$("dashboardFiltrarBtn").addEventListener("click", () => { window._dashFiltroActivo = true; loadDashboard().catch(e => showMsg(e.message)); });
$("dashboardLimpiarBtn").addEventListener("click", () => { window._dashFiltroActivo = false; resetMesAnio("selectorDashboard"); loadDashboard().catch(e => showMsg(e.message)); });

async function loadReportes() {
  const r = await api("/api/Reportes/resumen");
  $("resumenCards").innerHTML = [["Clientes", r.totalClientes], ["Facturas", r.totalFacturas], ["Facturado", money(r.totalFacturado)], ["IVA", money(r.totalIva)], ["Promedio", money(r.promedioFactura)]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  const pc = await api("/api/Reportes/total-por-cliente");
  $("porClienteBody").innerHTML = pc.map(x => `<tr><td>${x.nombre}</td><td>${x.totalFacturas}</td><td>${money(x.totalFacturado)}</td><td>${money(x.totalIva)}</td></tr>`).join("") || `<tr><td colspan="4">Sin datos</td></tr>`;
  await loadPorMes();
}
async function loadPorMes() {
  const anio = $("anioInput").value; const data = await api("/api/Reportes/total-por-mes" + (anio ? "?anio=" + anio : ""));
  $("porMesBody").innerHTML = data.map(x => `<tr><td>${x.anio}-${String(x.mes).padStart(2, "0")}</td><td>${x.totalFacturas}</td><td>${money(x.totalFacturado)}</td></tr>`).join("") || `<tr><td colspan="3">Sin datos</td></tr>`;
}
$("anioBtn").addEventListener("click", () => loadPorMes().catch(e => showMsg(e.message)));

async function loadClientes() {
  const buscar = $("clienteBuscar").value.trim();
  const params = new URLSearchParams({ page: window._cliPage, pageSize: TAM_PAGINA, empresaId: empresaActual() });
  if (buscar) params.set("buscar", buscar);
  const res = await api("/api/Clientes?" + params.toString());
  const visibles = Array.isArray(res) ? res : (res.items || []);
  const totalCli = Array.isArray(res) ? res.length : (res.total || 0);
  const totalPagCli = Math.max(1, Math.ceil(totalCli / TAM_PAGINA));
  if (window._cliPage > totalPagCli) window._cliPage = totalPagCli;
  if (visibles.length === 0 && window._cliPage > 1) { window._cliPage = 1; return loadClientes(); }
  $("clientesPagina").textContent = `Página ${window._cliPage} de ${totalPagCli} (${totalCli} clientes)`;
  clientesVisiblesCache = visibles;
  if (!buscar) {
    const todos = await api("/api/Clientes?" + new URLSearchParams({ page: 1, pageSize: 100, empresaId: empresaActual() }).toString());
    clientes = Array.isArray(todos) ? todos : (todos.items || []);
  }
  $("clientesBody").innerHTML = visibles.map(c => `<tr><td>${c.id}</td><td>${c.nombre}</td><td>${c.rfc}</td><td>${c.email}</td><td><button type="button" onclick="verCliente(${c.id})">Ver detalle</button> ${isOperador() ? "" : `<button type="button" onclick="editarCliente(${c.id})">Editar</button>`} ${isAdmin() ? `<button type="button" class="danger" onclick="borrarCliente(${c.id})">Borrar</button>` : ""}</td></tr>`).join("") || `<tr><td colspan="5">Sin resultados</td></tr>`;
  $("facturaCliente").innerHTML = clientes.map(c => `<option value="${c.id}">${c.nombre}</option>`).join("");
  const filtroSel = $("facturaClienteFiltro");
  const filtroVal = filtroSel.value;
  filtroSel.innerHTML = `<option value="">Todo cliente</option>` + clientes.map(c => `<option value="${c.id}">${c.nombre}</option>`).join("");
  filtroSel.value = filtroVal;
  if (!window._clienteFiltroRestaurado) {
    window._clienteFiltroRestaurado = true;
    try {
      const f = JSON.parse(localStorage.getItem(FILTROS_FACTURAS_KEY) || "{}");
      if (f.clienteId) filtroSel.value = f.clienteId;
    } catch { }
  }
}
$("clienteBuscarBtn").addEventListener("click", () => loadClientes().catch(e => showMsg(e.message)));
$("clienteBuscar").addEventListener("input", () => loadClientes().catch(e => showMsg(e.message)));
$("clienteLimpiarBtn").addEventListener("click", () => { $("clienteBuscar").value = ""; window._cliPage = 1; loadClientes().catch(e => showMsg(e.message)); });
$("clientesPrev").addEventListener("click", () => { if (window._cliPage > 1) { window._cliPage--; loadClientes().catch(e => showMsg(e.message)); } });
$("clientesNext").addEventListener("click", () => { window._cliPage++; loadClientes().catch(e => showMsg(e.message)); });
$("facturasPrev").addEventListener("click", () => { if (window._facPage > 1) { window._facPage--; loadFacturas().catch(e => showMsg(e.message)); } });
$("facturasNext").addEventListener("click", () => { window._facPage++; loadFacturas().catch(e => showMsg(e.message)); });

window.verCliente = async id => {
  const div = $("clienteDetalle");
  div.hidden = false;
  div.textContent = "Cargando historial...";
  try {
    const h = await api("/api/Clientes/" + id + "/historial");
    if (!h.facturas || h.facturas.length === 0) {
      div.innerHTML = `<b>${h.cliente.nombre}</b> (${h.cliente.rfc})<br>Sin facturas todavía`;
      return;
    }
    div.innerHTML += `<br><button type="button" onclick="verAdjuntosComentarios('Cliente',${id})">Archivos/Comentarios</button>`;
    if (isAdmin()) div.innerHTML += ` <button type="button" onclick="copiarPortalLink(${id})">Copiar link del cliente</button> <button type="button" onclick="regenerarPortalLink(${id})">Regenerar link</button><div id="portalLinkMsg" class="muted"></div>`;
    const lista = h.facturas.map(f => `<tr><td>${f.folio}</td><td>${String(f.fecha).slice(0, 10)}</td><td>${money(f.total)}</td><td>${money(f.neto)}</td></tr>`).join("");
    div.innerHTML = `<b>${h.cliente.nombre}</b> (${h.cliente.rfc})<br>Email: ${h.cliente.email || "-"} · Teléfono: ${h.cliente.telefono || "-"} · Notas: ${h.cliente.notas || "-"}<br>Total facturado: ${money(h.totalFacturado)}<br>Total pagado: ${money(h.totalPagado || 0)}<br>Total pendiente: ${money(h.totalPendiente || 0)}<br>Total neto recibido: ${money(h.totalNetoRecibido)}<br>Cantidad de facturas: ${h.cantidadFacturas}<br>Última factura: ${h.ultimaFactura ? h.ultimaFactura.folio : "-"}<div class="table-wrap"><table><thead><tr><th>Folio</th><th>Fecha</th><th>Total</th><th>Neto</th></tr></thead><tbody>${lista}</tbody></table></div>`;
  } catch (e) { showMsg(e.message); }
};
window.editarCliente = id => {
  const c = clientes.find(x => x.id === id) || clientesVisiblesCache.find(x => x.id === id);
  if (!c) return;
  $("clienteId").value = c.id; $("clienteNombre").value = c.nombre; $("clienteRfc").value = c.rfc; $("clienteEmail").value = c.email;
  $("clienteTelefono").value = c.telefono || ""; $("clienteNotas").value = c.notas || "";
  $("clienteRegimen").value = c.regimenFiscal || ""; $("clienteUsoCfdi").value = c.usoCFDI || ""; $("clienteCp").value = c.codigoPostal || "";
  $("clienteCancel").hidden = false;
};
$("clienteCancel").addEventListener("click", () => { $("clienteForm").reset(); $("clienteId").value = ""; $("clienteCancel").hidden = true; });
$("clienteForm").addEventListener("submit", async e => {
  e.preventDefault();
  const btn = $("clienteSubmitBtn");
  if (!$("clienteNombre").value.trim()) { msgLocal("clienteMsg", "Falta Nombre", false); return; }
  const rfcLen = $("clienteRfc").value.trim().length;
  if (rfcLen < 12 || rfcLen > 13) { msgLocal("clienteMsg", "RFC debe tener 12-13 caracteres", false); return; }
  if (!emailValido($("clienteEmail").value)) { msgLocal("clienteMsg", "Email no válido", false); return; }
  const body = { nombre: $("clienteNombre").value.trim(), rfc: $("clienteRfc").value.trim(), email: $("clienteEmail").value.trim(), telefono: $("clienteTelefono").value, notas: $("clienteNotas").value, regimenFiscal: $("clienteRegimen").value, usoCFDI: $("clienteUsoCfdi").value, codigoPostal: $("clienteCp").value.trim(), empresaId: empresaActual() };
  const restaurar = botonGuardando(btn);
  try {
    if ($("clienteId").value) await api("/api/Clientes/" + $("clienteId").value, { method: "PUT", body: JSON.stringify({ id: Number($("clienteId").value), ...body }) });
    else await api("/api/Clientes", { method: "POST", body: JSON.stringify(body) });
    $("clienteForm").reset(); $("clienteId").value = ""; $("clienteCancel").hidden = true;
    await Promise.all([loadClientes(), loadReportes()]);
    msgLocal("clienteMsg", "Cliente guardado", true);
  } catch (err) { msgLocal("clienteMsg", err.message || "No se pudo guardar el cliente", false); }
  finally { restaurar(); }
});
window.borrarCliente = async id => { if (!confirm("¿Borrar este cliente?")) return; try { await api("/api/Clientes/" + id, { method: "DELETE" }); await Promise.all([loadClientes(), loadFacturas(), loadReportes()]); } catch (e) { showMsg(e.message); } };

function facturaQuery() {
  const params = new URLSearchParams({ page: window._facPage, pageSize: TAM_PAGINA, empresaId: empresaActual() });
  const buscar = $("facturaBuscar").value.trim();
  if (buscar) params.set("buscar", buscar);
  if ($("facturaDesde").value) params.set("desde", $("facturaDesde").value);
  if ($("facturaHasta").value) params.set("hasta", $("facturaHasta").value);
  if ($("facturaClienteFiltro").value) params.set("clienteId", $("facturaClienteFiltro").value);
  if ($("facturaMontoMin").value) params.set("montoMin", $("facturaMontoMin").value);
  if ($("facturaEstadoFiltro").value) params.set("estadoCobro", $("facturaEstadoFiltro").value);
  if ($("facturaDecision").value) params.set("decision", $("facturaDecision").value);
  if ($("facturaVencimientoFiltro").value) params.set("vencimiento", $("facturaVencimientoFiltro").value);
  if ($("facturaMesFiltro").value) params.set("mes", $("facturaMesFiltro").value);
  guardarFiltrosFacturas();
  const q = params.toString();
  return q ? "?" + q : "";
}

function estadoFacturaBadge(f) {
  if (f.estadoCobro === "Pagada") return ["COBRADA", "conciliada"];
  const hoy = new Date(); hoy.setHours(0, 0, 0, 0);
  if (f.fechaVencimiento) {
    const v = new Date(f.fechaVencimiento);
    v.setHours(0, 0, 0, 0);
    if (v < hoy) return ["VENCIDA", "diferencia"];
    const dias = Math.round((v - hoy) / 86400000);
    if (dias <= 3) return [`VENCE EN ${dias} DÍA${dias === 1 ? "" : "S"}`, "faltante"];
  }
  return [f.estadoCobro === "Parcial" ? "PARCIAL" : "PENDIENTE", ""];
}
async function loadFacturas() {
  const res = await api("/api/Facturas" + facturaQuery());
  const data = Array.isArray(res) ? res : (res.items || []);
  const totalFac = Array.isArray(res) ? res.length : (res.total || 0);
  const totalMonto = Array.isArray(res) ? data.reduce((s, f) => s + Number(f.total || 0), 0) : Number(res.totalMonto || 0);
  const totalPagFac = Math.max(1, Math.ceil(totalFac / TAM_PAGINA));
  if (window._facPage > totalPagFac) window._facPage = totalPagFac;
  if (data.length === 0 && window._facPage > 1) { window._facPage = 1; return loadFacturas(); }
  $("facturasResumen").textContent = `${totalFac} facturas - Total: ${money(totalMonto)} · Página ${window._facPage} de ${totalPagFac}`;
  $("facturasBody").innerHTML = data.map(f => {
    const [badge, clase] = estadoFacturaBadge(f);
    return `<tr class="${clase}"><td>${f.id}</td><td>${f.folio}</td><td>${f.cliente ? f.cliente.nombre : f.clienteId}</td><td>${money(f.subtotal)}</td><td>${money(f.iva)}</td><td>${money(f.total)}</td><td><span class="badge-estado badge-${clase || "neutro"}">${badge}</span></td><td><button type="button" onclick="verFactura(${f.id})">Ver detalle</button> ${isOperador() ? "" : `<button type="button" onclick="clonarFactura(${f.id})">Clonar Factura</button>`} ${isAdmin() ? `<button type="button" class="danger" onclick="borrarFactura(${f.id})">Borrar</button>` : ""}</td></tr>`;
  }).join("") || `<tr><td colspan="8">No hay facturas con esos filtros</td></tr>`;
}
$("facturaFiltrarBtn").addEventListener("click", () => { window._facPage = 1; loadFacturas().catch(e => showMsg(e.message)); });
$("facturaBuscar").addEventListener("input", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaClienteFiltro").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaEstadoFiltro").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaMontoMin").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaDecision").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaVencimientoFiltro").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaMesFiltro").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaLimpiarBtn").addEventListener("click", () => { window._facPage = 1; $("facturaBuscar").value = ""; $("facturaDesde").value = ""; $("facturaHasta").value = ""; $("facturaClienteFiltro").value = ""; $("facturaMontoMin").value = ""; $("facturaEstadoFiltro").value = ""; $("facturaDecision").value = ""; $("facturaVencimientoFiltro").value = ""; $("facturaMesFiltro").value = ""; guardarFiltrosFacturas(); loadFacturas().catch(e => showMsg(e.message)); });

async function descargarArchivo(url, nombre) {
  const res = await fetch(url, { credentials: "same-origin" });
  if (!res.ok) throw new Error("No se pudo descargar (" + res.status + ")");
  const blob = await res.blob();
  const link = document.createElement("a");
  link.href = URL.createObjectURL(blob);
  link.download = nombre;
  link.click();
  URL.revokeObjectURL(link.href);
}
$("exportarExcelBtn").addEventListener("click", async () => {
  try { await descargarArchivo("/api/Exportaciones/facturas-excel" + facturaQuery(), "facturas.xlsx"); }
  catch (e) { showMsg(e.message); }
});
window.clonarFactura = async id => {
  try {
    await api("/api/Facturas/" + id + "/clonar", { method: "POST", body: "{}" });
    await loadFacturas();
    showMsg("Factura clonada con folio nuevo");
  } catch (e) { showMsg(e.message); }
};

$("exportarClientesBtn").addEventListener("click", async () => {
  try { await descargarArchivo("/api/Exportaciones/clientes-excel", "clientes.xlsx"); }
  catch (e) { showMsg(e.message); }
});

$("importarClientesBtn").addEventListener("click", async () => {
  const file = $("importarClientesArchivo").files[0];
  if (!file) { showMsg("Elige un Excel de clientes"); return; }
  const form = new FormData();
  form.append("archivo", file);
  try {
    const res = await fetch("/api/Clientes/importar-excel", { method: "POST", credentials: "same-origin", body: form });
    if (!res.ok) throw new Error(await res.text());
    const data = await res.json();
    showMsg(data.mensaje || ("Se importaron " + data.importados + " clientes, " + data.yaExistian + " ya existían"));
    await loadClientes();
  } catch (e) { showMsg(e.message); }
});

async function loadUsuarios() {
  const users = await api("/api/Admin/usuarios");
  $("usuariosBody").innerHTML = users.map(u => `<tr><td>${u.id}</td><td>${u.nombre}</td><td>${u.email}</td><td>${u.rol}</td><td>${u.activo ? "Sí" : "No"}</td><td>${u.rol !== "Admin" && u.activo ? `<button type="button" class="danger" onclick="desactivarOperador(${u.id})">Desactivar</button>` : ""}</td></tr>`).join("");
  const est = await api("/api/Admin/estadisticas");
  $("estadisticasSistema").innerHTML = `Estadísticas: ${est.totalClientes} clientes, ${est.totalFacturas} facturas, ${est.totalUsuarios} usuarios, ${Number(est.espacioUsadoBytes || 0).toLocaleString("es-MX")} bytes`;
}

window.desactivarOperador = async id => {
  if (!confirm("Desactivar usuario? Su sesion expira de inmediato.")) return;
  try { await api("/api/Admin/usuarios/" + id + "/desactivar", { method: "POST", body: "{}" }); await loadUsuarios(); }
  catch (e) { showMsg(e.message); }
};
$("crearUsuarioBtn").addEventListener("click", async () => {
  try {
    $("nuevoUsuarioMsg").textContent = "Creando...";
    const r = await api("/api/Admin/usuarios", { method: "POST", body: JSON.stringify({ nombre: $("nuevoUsuarioNombre").value.trim(), email: $("nuevoUsuarioEmail").value.trim(), rol: $("nuevoUsuarioRol").value, password: $("nuevoUsuarioPass").value }) });
    $("nuevoUsuarioMsg").textContent = r.passwordGenerado ? "Creado. Password: " + r.passwordGenerado : "Creado";
    await loadUsuarios();
  } catch (e) { $("nuevoUsuarioMsg").textContent = ""; showMsg(e.message); }
});

$("usuariosBtn").addEventListener("click", async () => {
  const panel = $("usuariosPanel");
  panel.hidden = !panel.hidden;
  if (!panel.hidden) { try { await loadUsuarios(); } catch (e) { showMsg(e.message); } }
});

$("respaldoCompletoBtn").addEventListener("click", async () => {
  try { await descargarArchivo("/api/Exportaciones/respaldo-completo-excel", "respaldo-completo.xlsx"); }
  catch (e) { showMsg(e.message); }
});

$("marcarPagadaBtn").addEventListener("click", async () => {
  const id = $("marcarPagadaBtn").dataset.facturaId;
  if (!id) return;
  try {
    await api("/api/Facturas/" + id + "/marcar-pagada", { method: "POST", body: "{}" });
    showMsg("Factura marcada como Pagada");
    await Promise.all([loadFacturas(), loadCobro(), loadDashboard()]);
    verFactura(Number(id));
  } catch (e) { showMsg(e.message); }
});

async function loadCobro() {
  const d = await api("/api/Reportes/cobro");
  const hoyP = new Date(); hoyP.setHours(0, 0, 0, 0);
  const en7P = new Date(hoyP); en7P.setDate(en7P.getDate() + 7);
  const estadoPend = x => {
    if (!x.fechaVencimiento) return ["Al corriente", "conciliada"];
    const v = new Date(x.fechaVencimiento);
    if (v < hoyP) return ["Vencida", "diferencia"];
    if (v <= en7P) return ["Por vencer", "faltante"];
    return ["Al corriente", "conciliada"];
  };
  const pendientes = d.pendientes || [];
  $("pendientesCards").innerHTML = [["Facturas pendientes de pago", pendientes.length], ["Por vencer en 7 días", (d.porVencer || []).length], ["Total pendiente por cobrar", money(d.totalPendientePorCobrar)]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  $("pendientesBody").innerHTML = pendientes.map(x => { const [txt, clase] = estadoPend(x); return `<tr class="${clase}"><td>${x.folio}</td><td>${x.cliente}</td><td>${String(x.fechaVencimiento || "").slice(0, 10)}</td><td>${money(x.total)}</td><td>${txt} <button type="button" onclick="copiarWhatsApp('${x.folio}', '${(x.cliente || "").replace(/'/g, "")}', ${x.total}, '${String(x.fechaVencimiento || "").slice(0, 10)}')">Copiar WhatsApp</button></td></tr>`; }).join("") || `<tr><td colspan="5">Sin pendientes</td></tr>`;
  window.copiarWhatsApp = async (folio, cliente, monto, vence) => {
    const texto = `Hola ${cliente}, tu factura ${folio} por $${monto} vence ${vence}, ¿me confirmas pago? - FiscaBT`;
    try { await navigator.clipboard.writeText(texto); showMsg("Mensaje copiado"); }
    catch { prompt("Copia el mensaje:", texto); }
  };
  $("cobroCards").innerHTML = [["Total Pendiente por cobrar", money(d.totalPendientePorCobrar)], ["Total Cobrado", money(d.totalCobrado)]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  $("flujoCajaCards").innerHTML = [["Flujo de caja del mes: Cobrado - Pendiente", money(Number(d.totalCobrado) - Number(d.totalPendientePorCobrar))]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  const fila = x => `<tr><td>${x.folio}</td><td>${x.cliente}</td><td>${String(x.fechaVencimiento || "").slice(0, 10)}</td><td>${money(x.total)}</td></tr>`;
  $("porVencerBody").innerHTML = d.porVencer.map(fila).join("") || `<tr><td colspan="4">Sin facturas por vencer</td></tr>`;
  $("vencidasBody").innerHTML = d.vencidas.map(fila).join("") || `<tr><td colspan="4">Sin facturas vencidas</td></tr>`;
}

async function loadUrgente() {
  const d = await api("/api/Reportes/por-cobrar-urgente");
  const badge = $("urgentesBadge");
  const total = Number(d.vencidas || 0) + Number(d.porVencer3Dias || 0);
  badge.hidden = total === 0;
  $("urgentesCount").textContent = total;
  $("urgenteBody").innerHTML = (d.items || []).map(x => {
    const etiqueta = x.marca === "VENCIDA" ? "VENCIDA" : x.marca === "POR_VENCER" ? `VENCE EN ${x.diasRestantes} DÍA${x.diasRestantes === 1 ? "" : "S"}` : "AL CORRIENTE";
    const clase = x.marca === "VENCIDA" ? "diferencia" : x.marca === "POR_VENCER" ? "faltante" : "";
    return `<tr class="${clase}"><td>${x.folio}</td><td>${x.cliente}</td><td>${money(x.total)}</td><td>${String(x.fechaVencimiento || "").slice(0, 10)}</td><td><span class="badge-estado badge-${clase || "neutro"}">${etiqueta}</span></td></tr>`;
  }).join("") || `<tr><td colspan="5">Sin pendientes</td></tr>`;
}

async function loadReporteMensual() {
  const hoy = new Date();
  const mes = Number($("reporteMes").value || (hoy.getMonth() + 1));
  const anio = Number($("reporteAnio").value || hoy.getFullYear());
  const d = await api(`/api/Reportes/mensual?anio=${anio}&mes=${mes}`);
  const comp = d.comparativaMesAnterior || {};
  const filas = [["Periodo", `${anio}-${String(mes).padStart(2, "0")}`], ["Total facturado", money(d.totalFacturado)], ["Total IVA", money(d.totalIva)], ["Total comisiones", money(d.totalComisiones)], ["Total neto", money(d.totalNeto)], ["Cantidad de facturas", d.cantidadFacturas ?? 0], ["Cantidad de clientes nuevos", d.cantidadClientesNuevos ?? 0]];
  $("reporteMensualCards").innerHTML = [...filas, ["Facturado este mes", money(comp.facturadoEsteMes || 0)], ["Mes anterior", money(comp.facturadoMesAnterior || 0)], ["% cambio", (comp.porcentajeCambio || 0) + "%"]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  $("reporteMensualTabla").innerHTML = `<table><thead><tr><th>Concepto</th><th>Valor</th></tr></thead><tbody>` + filas.map(([k, v]) => `<tr><td>${k}</td><td>${v}</td></tr>`).join("") + `</tbody></table>`;
  if (d.advertencia) showMsg(d.advertencia);
  return d;
}
$("reporteVerBtn").addEventListener("click", async () => {
  const btn = $("reporteVerBtn");
  const orig = btn.textContent;
  btn.disabled = true;
  btn.textContent = "Cargando...";
  try {
    await loadReporteMensual();
    $("reporteMensualSection").scrollIntoView({ behavior: "smooth", block: "start" });
  } catch (e) {
    const m = e.message || "Error desconocido";
    showMsg(m);
    alert("No se pudo cargar el reporte: " + m);
  } finally {
    btn.disabled = false;
    btn.textContent = orig;
  }
});
$("reporteExcelBtn").addEventListener("click", async () => {
  const hoy = new Date();
  const mes = Number($("reporteMes").value || (hoy.getMonth() + 1));
  const anio = Number($("reporteAnio").value || hoy.getFullYear());
  try { await descargarArchivo(`/api/Exportaciones/reporte-mensual-excel?anio=${anio}&mes=${mes}`, "reporte-mensual.xlsx"); }
  catch (e) { showMsg(e.message); }
});

async function loadAuditoria() {
  const params = new URLSearchParams();
  if ($("auditoriaUsuario").value.trim()) params.set("usuario", $("auditoriaUsuario").value.trim());
  if ($("auditoriaFecha").value) params.set("fecha", $("auditoriaFecha").value);
  const q = params.toString();
  const rows = await api("/api/Admin/auditoria" + (q ? "?" + q : ""));
  $("auditoriaBody").innerHTML = rows.map(a => `<tr><td>${String(a.fecha).slice(0, 19).replace("T", " ")}</td><td>${a.usuario}</td><td>${a.accion}</td><td>${a.detalle}</td><td>${a.ip || ""}</td></tr>`).join("") || `<tr><td colspan="5">Sin registros</td></tr>`;
}
$("auditoriaBtn").addEventListener("click", async () => {
  const panel = $("auditoriaPanel");
  panel.hidden = !panel.hidden;
  if (!panel.hidden) { try { await loadAuditoria(); } catch (e) { showMsg(e.message); } }
});
function formatoPeso(b) {
  if (b == null) return "";
  if (b < 1024) return b + " B";
  if (b < 1048576) return (b / 1024).toFixed(1) + " KB";
  return (b / 1048576).toFixed(2) + " MB";
}
async function loadRespaldos() {
  const rows = await api("/api/Admin/respaldos");
  $("respaldosBody").innerHTML = rows.map(r => `<tr><td>${String(r.fechaUtc).slice(0, 19).replace("T", " ")}</td><td>${r.nombre}</td><td>${formatoPeso(r.pesoBytes)}</td><td><button type="button" data-descargar="${r.nombre}">Descargar</button> <button type="button" data-restaurar="${r.nombre}">Restaurar</button></td></tr>`).join("") || `<tr><td colspan="4">Sin respaldos todavía</td></tr>`;
  $("respaldosBody").querySelectorAll("[data-descargar]").forEach(b => b.addEventListener("click", async () => {
    try {
      const res = await fetch("/api/Admin/respaldos/" + encodeURIComponent(b.dataset.descargar), { credentials: "same-origin" });
      if (!res.ok) throw new Error("No se pudo descargar (" + res.status + ")");
      const blob = await res.blob();
      const link = document.createElement("a");
      link.href = URL.createObjectURL(blob);
      link.download = b.dataset.descargar;
      link.click();
      URL.revokeObjectURL(link.href);
    } catch (e) { showMsg(e.message); }
  }));
  $("respaldosBody").querySelectorAll("[data-restaurar]").forEach(b => b.addEventListener("click", async () => {
    const confirma = prompt("Vas a SOBRESCRIBIR la base actual con " + b.dataset.restaurar + ". Se guarda un respaldo previo primero. Escribe RESTAURAR para confirmar:");
    if (confirma !== "RESTAURAR") return;
    try {
      $("respaldosMsg").textContent = "Restaurando...";
      const r = await api("/api/Admin/respaldos/restaurar", { method: "POST", body: JSON.stringify({ nombre: b.dataset.restaurar, confirmacion: "RESTAURAR" }) });
      $("respaldosMsg").textContent = "Restaurado " + r.restaurado + ". Recarga la página.";
      await loadRespaldos();
    } catch (e) { $("respaldosMsg").textContent = ""; showMsg(e.message); }
  }));
}
async function loadConfig() {
  const c = await api("/api/Admin/configuracion");
  $("cfgSmtpHost").value = c.smtpHost || "";
  $("cfgSmtpPort").value = c.smtpPort || "587";
  $("cfgSmtpUser").value = c.smtpUser || "";
  $("cfgWhatsapp").value = c.whatsappNumero || "";
  $("cfgPassInfo").textContent = "Password SMTP por variable: " + (c.passConfigurado ? "configurado" : "NO configurado");
  if (c.logoUrl) { $("cfgLogoImg").src = c.logoUrl; $("cfgLogoImg").hidden = false; }
  if (c.firmaUrl) { $("cfgFirmaImg").src = c.firmaUrl; $("cfgFirmaImg").hidden = false; }
  await loadConfigPagos();
async function subirImagen(inputId, ruta) {
  const archivo = $(inputId).files[0];
  if (!archivo) { $("cfgImgMsg").textContent = "Elige un PNG primero"; return; }
  const datos = new FormData();
  datos.append("archivo", archivo);
  try {
    $("cfgImgMsg").textContent = "Subiendo...";
    const res = await fetch("/api/Admin/configuracion/" + ruta, { method: "POST", body: datos, credentials: "same-origin" });
    if (!res.ok) throw new Error((await res.text()) || ("Error " + res.status));
    $("cfgImgMsg").textContent = "Subido";
    await loadConfig();
  } catch (e) { $("cfgImgMsg").textContent = ""; showMsg(e.message); }
}
$("cfgLogoBtn").addEventListener("click", () => subirImagen("cfgLogo", "logo"));
$("cfgFirmaBtn").addEventListener("click", () => subirImagen("cfgFirma", "firma"));
}
$("cfgGuardarBtn").addEventListener("click", async () => {
  try {
    $("cfgMsg").textContent = "Guardando...";
    await api("/api/Admin/configuracion", { method: "POST", body: JSON.stringify({ smtpHost: $("cfgSmtpHost").value.trim(), smtpPort: $("cfgSmtpPort").value.trim(), smtpUser: $("cfgSmtpUser").value.trim(), whatsappNumero: $("cfgWhatsapp").value.trim() }) });
    $("cfgMsg").textContent = "Configuracion guardada";
  } catch (e) { $("cfgMsg").textContent = ""; showMsg(e.message); }
});
async function loadConfigPagos() {
  try {
    const p = await api("/api/Admin/configuracion/pagos");
    $("cfgModoPago").value = p.modoPago || "manual";
    $("cfgPagosInfo").textContent = "Stripe: " + (p.stripeConfigurado ? "configurado" : "NO") + " | Mercado Pago: " + (p.mercadoPagoConfigurado ? "configurado" : "NO") + " (keys solo por variables de entorno)";
  } catch (e) { $("cfgPagosInfo").textContent = ""; }
}
$("cfgPagosBtn").addEventListener("click", async () => {
  try {
    $("cfgPagosMsg").textContent = "Guardando...";
    const r = await api("/api/Admin/configuracion/pagos", { method: "POST", body: JSON.stringify({ modoPago: $("cfgModoPago").value }) });
    $("cfgPagosMsg").textContent = "Pagos en modo " + r.modoPago;
  } catch (e) { $("cfgPagosMsg").textContent = ""; showMsg(e.message); }
});
function contaQuery() {
  const p = new URLSearchParams({ anio: $("contaAnio").value || new Date().getFullYear(), mes: $("contaMes").value || (new Date().getMonth() + 1), empresaId: empresaActual() });
  return p.toString();
}
async function loadContabilidad() {
  const r = await api("/api/Contabilidad/resumen?" + contaQuery());
  const filas = [["Facturado", r.facturado], ["IVA cobrado", r.ivaCobrado], ["IVA por cobrar", r.ivaPorCobrar], ["Comisiones", r.comisiones], ["Neto", r.neto], ["Gastos", r.gastos], ["Utilidad", r.utilidad], ["Mes", r.cerrado ? "CERRADO" : "Abierto"]];
  $("contaBody").innerHTML = filas.map(([k, v]) => `<tr><td>${k}</td><td>${typeof v === "number" ? money(v) : v}</td></tr>`).join("");
  $("contaMsg").textContent = "";
}
async function loadEstado() {
  const r = await api("/api/Admin/estado");
  const filas = [["Version", r.version], ["Commit", r.commit], ["Salud", r.salud], ["Facturas", r.facturas], ["Clientes", r.clientes], ["Usuarios", r.usuarios], ["Ultimo respaldo", r.ultimoRespaldo || "ninguno"], ["Peso respaldo", r.pesoRespaldoBytes], ["Ultimo deploy", String(r.ultimoDeploy).slice(0, 19).replace("T", " ")], ["Tests", r.tests]];
  $("estadoBody").innerHTML = filas.map(([k, v]) => `<tr><td>${k}</td><td>${v}</td></tr>`).join("");
}
$("estadoTodoBtn").addEventListener("click", async () => {
  const lineas = [];
  try { const h = await api("/health"); lineas.push("Health: " + (h.status || "ok")); }
  catch (e) { lineas.push("Health: FALLO " + e.message); }
  try { const r = await api("/api/Admin/estado"); lineas.push("Estado: salud " + r.salud + ", facturas " + r.facturas + ", clientes " + r.clientes); }
  catch (e) { lineas.push("Estado: FALLO " + e.message); }
  try { const a = await api("/api/Alertas"); lineas.push("Alertas: " + a.total + " activas"); }
  catch (e) { lineas.push("Alertas: FALLO " + e.message); }
  showMsg(lineas.join(" | "));
});
$("estadoVerBtn").addEventListener("click", () => loadEstado().catch(e => showMsg(e.message)));
let resumenIAId = null;
async function loadResumenIA() {
  const hoy = new Date();
  const a = Number($("resumenIAAnio").value || hoy.getFullYear()), m = Number($("resumenIAMes").value || (hoy.getMonth() + 1));
  try {
    const r = await api(`/api/ResumenIA?anio=${a}&mes=${m}`);
    if (r.existe) {
      resumenIAId = r.id;
      $("resumenIATexto").textContent = r.texto;
      $("resumenIALineas").innerHTML = r.texto.split("\n").slice(1, 3).join("<br>");
    } else {
      resumenIAId = null;
      $("resumenIATexto").textContent = "Sin resumen para ese mes. Genera uno.";
      $("resumenIALineas").textContent = "Sin resumen generado";
    }
  } catch (e) { if (isAdmin()) throw e; resumenIAId = null; }
}
async function loadResumenIACard() {
  if (!isAdmin()) return;
  const hoy = new Date();
  try {
    const r = await api(`/api/ResumenIA?anio=${hoy.getFullYear()}&mes=${hoy.getMonth() + 1}`);
    if (r.existe) $("resumenIALineas").innerHTML = r.texto.split("\n").slice(1, 3).join("<br>");
  } catch { }
}
$("resumenIAGenBtn").addEventListener("click", async () => {
  try {
    $("resumenIAMsg").textContent = "Generando...";
    const hoy = new Date();
    const r = await api("/api/ResumenIA/generar", { method: "POST", body: JSON.stringify({ anio: Number($("resumenIAAnio").value || hoy.getFullYear()), mes: Number($("resumenIAMes").value || (hoy.getMonth() + 1)) }) });
    resumenIAId = r.id;
    $("resumenIATexto").textContent = r.texto;
    $("resumenIAMsg").textContent = "Listo";
    await loadResumenIACard();
  } catch (e) { $("resumenIAMsg").textContent = ""; showMsg(e.message); }
});
$("resumenIAPdfBtn").addEventListener("click", async () => {
  try {
    if (!resumenIAId) { showMsg("Genera el resumen primero"); return; }
    await descargarArchivo("/api/ResumenIA/" + resumenIAId + "/pdf", "resumen-ia.pdf");
  } catch (e) { showMsg(e.message); }
});
window.copiarPortalLink = async id => {
  try {
    const r = await api("/api/Clientes/" + id + "/portal-link", { method: "POST" });
    const url = location.origin + r.url;
    if (navigator.clipboard) await navigator.clipboard.writeText(url);
    $("portalLinkMsg").textContent = "Link: " + url;
  } catch (e) { showMsg(e.message); }
};
window.regenerarPortalLink = async id => {
  if (!confirm("Regenerar el link? El anterior dejara de funcionar.")) return;
  try {
    const r = await api("/api/Clientes/" + id + "/portal-regenerar", { method: "POST" });
    const url = location.origin + r.url;
    if (navigator.clipboard) await navigator.clipboard.writeText(url);
    $("portalLinkMsg").textContent = "Nuevo link: " + url;
  } catch (e) { showMsg(e.message); }
};
$("contaVerBtn").addEventListener("click", () => loadContabilidad().catch(e => showMsg(e.message)));
$("contaExcelBtn").addEventListener("click", async () => {
  try { await descargarArchivo("/api/Contabilidad/exportar-excel?" + contaQuery(), "contabilidad.xlsx"); }
  catch (e) { showMsg(e.message); }
});
$("contaCerrarBtn").addEventListener("click", async () => {
  if (!confirm("Cerrar el mes? No se podra editar ni borrar facturas de ese mes.")) return;
  try {
    await api("/api/Contabilidad/cerrar-mes", { method: "POST", body: JSON.stringify({ anio: Number($("contaAnio").value), mes: Number($("contaMes").value) }) });
    $("contaMsg").textContent = "Mes cerrado";
    await loadContabilidad();
  } catch (e) { showMsg(e.message); }
});
$("contaReabrirBtn").addEventListener("click", async () => {
  const c = prompt("Escribe REABRIR para reabrir el mes:");
  if (c !== "REABRIR") return;
  try {
    await api("/api/Contabilidad/reabrir-mes", { method: "POST", body: JSON.stringify({ anio: Number($("contaAnio").value), mes: Number($("contaMes").value), confirmacion: "REABRIR" }) });
    $("contaMsg").textContent = "Mes reabierto";
    await loadContabilidad();
  } catch (e) { showMsg(e.message); }
});
$("cfgEnviarBtn").addEventListener("click", async () => {
  try {
    $("cfgMsg").textContent = "Enviando...";
    const r = await api("/api/Admin/enviar-recordatorios", { method: "POST" });
    $("cfgMsg").textContent = "Recordatorios enviados: " + r.enviados;
  } catch (e) { $("cfgMsg").textContent = ""; showMsg(e.message); }
});
$("todoZipBtn").addEventListener("click", async () => {
  try {
    $("respaldosMsg").textContent = "Generando ZIP...";
    await descargarArchivo("/api/Admin/respaldos/todo-zip", "fiscabt-todo.zip");
    $("respaldosMsg").textContent = "ZIP descargado";
  } catch (e) { $("respaldosMsg").textContent = ""; showMsg(e.message); }
});
$("crearRespaldoBtn").addEventListener("click", async () => {
  try {
    $("respaldosMsg").textContent = "Creando respaldo...";
    const r = await api("/api/Admin/respaldos", { method: "POST" });
    $("respaldosMsg").textContent = "Respaldo creado: " + r.archivo;
    await loadRespaldos();
  } catch (e) { $("respaldosMsg").textContent = ""; showMsg(e.message); }
});

document.querySelectorAll("#mainMenu .menu-btn[data-target]").forEach(b => b.addEventListener("click", async () => {
  const el = $(b.dataset.target);
  if (!el) return;
  el.hidden = false;
  el.scrollIntoView({ behavior: "smooth", block: "start" });
  if (b.dataset.target === "auditoriaPanel") { try { await loadAuditoria(); } catch (e) { showMsg(e.message); } }
  if (b.dataset.target === "respaldosPanel") { try { await loadRespaldos(); } catch (e) { showMsg(e.message); } }
  if (b.dataset.target === "configPanel") { try { await loadConfig(); } catch (e) { showMsg(e.message); } }
  if (b.dataset.target === "contaPanel") { try { await loadContabilidad(); } catch (e) { showMsg(e.message); } }
  if (b.dataset.target === "estadoPanel") { try { await loadEstado(); } catch (e) { showMsg(e.message); } }
  if (b.dataset.target === "resumenIAPanel") { try { await loadResumenIA(); } catch (e) { showMsg(e.message); } }
  document.querySelectorAll("#mainMenu .menu-btn").forEach(x => x.classList.remove("activo"));
  b.classList.add("activo");
}));
$("menuProbarBtn").addEventListener("click", () => $("probarTodoBtn").click());
$("masMenuBtn").addEventListener("click", () => $("mainMenu").classList.toggle("menu-expandida"));
$("fabNueva").addEventListener("click", () => {
  const panel = $("facturasPanel");
  panel.hidden = false;
  panel.scrollIntoView({ behavior: "smooth", block: "start" });
  setTimeout(() => $("facturaCliente").focus(), 400);
});
$("auditoriaBuscarBtn").addEventListener("click", () => loadAuditoria().catch(e => showMsg(e.message)));
$("cargarPruebaBtn").addEventListener("click", async () => {
  const btn = $("cargarPruebaBtn");
  if (location.hostname.includes("fiscabt-prod")) { showMsg("No disponible en Prod"); return; }
  const restaurar = botonGuardando(btn);
  try {
    const r = await api("/api/Admin/seed-prueba", { method: "POST", body: "{}" });
    showMsg(r.mensaje + ": " + r.creados.proveedores + " proveedores, " + r.creados.clientes + " clientes, " + r.creados.facturas + " facturas, " + r.creados.gastos + " gastos");
    await Promise.all([loadEmpresas(), loadProveedores(), loadClientes(), loadFacturas(), loadGastos(), loadDashboard(), loadReportes(), loadReporteMensual(), loadGraficas(), loadCobro()]);
  } catch (e) { showMsg(e.message); }
  finally { restaurar(); }
});
$("borrarPruebaBtn").addEventListener("click", async () => {
  if (!confirm("¿Estás seguro?")) return;
  try {
    const r = await api("/api/Admin/borrar-datos-prueba", { method: "POST", body: "{}" });
    showMsg(`Datos de prueba borrados: ${r.clientesBorrados} clientes, ${r.facturasBorradas} facturas`);
    await Promise.all([loadEmpresas(), loadProveedores(), loadClientes(), loadFacturas(), loadGastos(), loadReportes(), loadDashboard(), loadCobro(), loadGraficas()]);
  } catch (e) { showMsg(e.message); }
});

$("descargarPdfBtn").addEventListener("click", async () => {
  const id = $("descargarPdfBtn").dataset.facturaId;
  if (!id) return;
  try { await descargarArchivo("/api/Exportaciones/factura/" + id + "/pdf", "factura.pdf"); }
  catch (e) { showMsg(e.message); }
});
$("descargarXmlBtn").addEventListener("click", async () => {
  const id = $("descargarXmlBtn").dataset.facturaId;
  if (!id) return;
  try { await descargarArchivo("/api/Exportaciones/factura/" + id + "/xml-contador", "factura-contador.xml"); }
  catch (e) { showMsg(e.message); }
});
function calcFactura() { const s = Number($("facturaSubtotal").value || 0); $("facturaCalc").textContent = `IVA: ${money(s * 0.16)} · Total: ${money(s * 1.16)}`; }
$("facturaSubtotal").addEventListener("input", calcFactura);
async function sugerirFolioSiVacio() {
  if ($("facturaFolio").value.trim() || !$("facturaCliente").value) return;
  try {
    const r = await api("/api/Facturas/siguiente-folio?clienteId=" + $("facturaCliente").value);
    if (!$("facturaFolio").value.trim()) $("facturaFolio").value = r.folio;
  } catch (e) { showMsg(e.message); }
}
$("facturaCliente").addEventListener("change", sugerirFolioSiVacio);
$("folioSugerirBtn").addEventListener("click", async () => {
  if (!$("facturaCliente").value) { msgLocal("facturaMsg", "Falta seleccionar Cliente", false); return; }
  try {
    const r = await api("/api/Facturas/siguiente-folio?clienteId=" + $("facturaCliente").value);
    $("facturaFolio").value = r.folio;
  } catch (e) { msgLocal("facturaMsg", e.message || "No se pudo sugerir folio", false); }
});
$("facturaForm").addEventListener("submit", async e => {
  e.preventDefault();
  const btn = $("facturaSubmitBtn");
  if (!$("facturaCliente").value) { msgLocal("facturaMsg", "Falta seleccionar Cliente", false); return; }
  if (!$("facturaFolio").value.trim()) { msgLocal("facturaMsg", "Falta Folio", false); return; }
  if (!Number($("facturaSubtotal").value)) { msgLocal("facturaMsg", "Falta Subtotal mayor a 0", false); return; }
  const restaurar = botonGuardando(btn);
  try { await api("/api/Facturas", { method: "POST", body: JSON.stringify({ clienteId: Number($("facturaCliente").value), folio: $("facturaFolio").value, subtotal: Number($("facturaSubtotal").value), fechaVencimiento: $("facturaVencimiento").value || null, estadoCobro: $("facturaEstadoCobro").value, notas: $("facturaNotas").value, descripcion: $("facturaDescripcion").value, conceptoId: $("facturaConcepto").value ? Number($("facturaConcepto").value) : null, descuentoPorcentaje: Number($("facturaDescuento").value || 0), metodoPago: $("facturaMetodoPago").value, formaPago: $("facturaFormaPago").value, esRecurrente: $("facturaRecurrente").checked, frecuencia: $("facturaRecurrente").checked ? "Mensual" : "", empresaId: empresaActual() }) }); $("facturaForm").reset(); calcFactura(); await Promise.all([loadFacturas(), loadReportes(), loadCobro()]); msgLocal("facturaMsg", "Factura creada", true); }
  catch (err) { msgLocal("facturaMsg", err.message || "No se pudo crear la factura", false); }
  finally { restaurar(); }
});

$("linkCobroBtn").addEventListener("click", async () => {
  try {
    const id = $("linkCobroBtn").dataset.facturaId;
    const r = await api("/api/Facturas/" + id + "/link-cobro", { method: "POST" });
    const url = location.origin + r.url;
    if (navigator.clipboard) await navigator.clipboard.writeText(url);
    $("linkCobroMsg").textContent = "Link: " + url + " (expira " + String(r.expira).slice(0, 10) + ")";
  } catch (e) { showMsg(e.message); }
});
window.borrarFactura = async id => { if (!confirm("¿Borrar esta factura?")) return; try { await api("/api/Facturas/" + id, { method: "DELETE" }); await Promise.all([loadFacturas(), loadReportes()]); } catch (e) { showMsg(e.message); } };

initApp().catch(e => { $("loginError").textContent = e.message; });
if ("serviceWorker" in navigator) { navigator.serviceWorker.register("/sw.js").catch(() => {}); }
let instalacionPendiente = null;
window.addEventListener("beforeinstallprompt", e => { e.preventDefault(); instalacionPendiente = e; $("instalarAppBtn").hidden = false; });
$("instalarAppBtn").addEventListener("click", async () => {
  if (!instalacionPendiente) return;
  instalacionPendiente.prompt();
  instalacionPendiente = null;
  $("instalarAppBtn").hidden = true;
});
window.verFactura = async id => {
  try {
    const f = await api("/api/Facturas/" + id);
    $("facturaDetalle").hidden = false;
    $("facturaDetalle").textContent = JSON.stringify(f, null, 2);
    $("descargarPdfBtn").hidden = false;
    $("descargarPdfBtn").dataset.facturaId = id;
    $("descargarXmlBtn").hidden = false;
    $("descargarXmlBtn").dataset.facturaId = id;
    $("linkCobroBtn").hidden = isSoloVer();
    $("linkCobroBtn").dataset.facturaId = id;
    $("linkCobroMsg").textContent = "";
    $("marcarPagadaBtn").hidden = isOperador();
    $("marcarPagadaBtn").dataset.facturaId = id;
    $("qrDetalle").hidden = false;
    $("qrDetalle").innerHTML = `<b>QR / UUID</b><br>UUID: ${f.folioFiscal || "-"}<br><img src="/api/Exportaciones/factura/${id}/qr-svg" width="120" height="120"><br><button type="button" onclick="verAdjuntosComentarios('Factura',${id})">Archivos/Comentarios</button>`;
    cargarComision(id);
    cargarAntifraude(id);
    cargarAbonos(id);
  } catch (e) { showMsg(e.message); }
};

async function cargarComision(facturaId) {
  const div = $("comisionDetalle");
  div.hidden = false;
  div.textContent = "Cargando comisión...";
  try {
    const c = await api("/api/Comisiones/por-factura/" + facturaId);
    div.innerHTML = `<b>Comisión</b><br>Total: ${money(c.totalFactura)}<br>MDR 3.5%: ${money(c.montoComision)}<br>IVA Comisión: ${money(c.ivaComision)}<br><b>Neto Comercio: ${money(c.netoComercio)}</b>`;
  } catch (e) {
    div.innerHTML = `<b>Comisión</b><br>Sin comisión calculada<br><button type="button" onclick="calcularComision(${facturaId})">Calcular Comisión</button>`;
  }
}

window.calcularComision = async facturaId => {
  try {
    await api("/api/Comisiones/calcular", { method: "POST", body: JSON.stringify({ facturaId }) });
    cargarComision(facturaId);
  } catch (e) { showMsg(e.message); }
};

async function cargarAntifraude(facturaId) {
  const div = $("antifraudeDetalle");
  div.hidden = false;
  div.className = "detalle";
  div.textContent = "Cargando antifraude...";
  try {
    const a = await api("/api/Antifraude/por-factura/" + facturaId);
    const clase = a.decision === "APROBADA" ? "antifraude-aprobada" : a.decision === "REVISION" ? "antifraude-revision" : "antifraude-rechazada";
    div.className = "detalle " + clase;
    div.innerHTML = `<b>Antifraude</b><br>Score: ${a.score}<br>Decisión: <b>${a.decision}</b><br>Reglas: ${a.reglasDisparadas || "Ninguna"}`;
  } catch (e) {
    div.innerHTML = `<b>Antifraude</b><br>Sin evaluación antifraude<br><button type="button" onclick="evaluarAntifraude(${facturaId})">Evaluar Antifraude</button>`;
  }
}

window.evaluarAntifraude = async facturaId => {
  try {
    await api("/api/Antifraude/evaluar", { method: "POST", body: JSON.stringify({ facturaId }) });
    cargarAntifraude(facturaId);
  } catch (e) { showMsg(e.message); }
};

function pintarConciliacion(rows) {
  $("conciliacionBody").innerHTML = rows.map(c => {
    const clase = c.estado === "CONCILIADA" ? "conciliada" : c.estado === "DIFERENCIA MONTO" ? "diferencia" : "faltante";
    return `<tr class="${clase}"><td>${c.folio}</td><td>${c.totalSistema == null ? "—" : money(c.totalSistema)}</td><td>${c.totalArchivo == null ? "—" : money(c.totalArchivo)}</td><td>${money(c.diferencia)}</td><td>${c.estado}</td><td>${c.referencia || ""}</td></tr>`;
  }).join("") || `<tr><td colspan="6">Sin resultados, sube un CSV</td></tr>`;
}

async function loadConciliacion() {
  pintarConciliacion(await api("/api/Conciliacion/reporte"));
}

let conceptosCache = [];
async function loadConceptos() {
  conceptosCache = await api("/api/Conceptos");
  const opts = `<option value="">Sin concepto</option>` + conceptosCache.filter(c => c.activo).map(c => `<option value="${c.id}">${c.nombre} - ${money(c.precio)}</option>`).join("");
  $("facturaConcepto").innerHTML = opts;
  $("cotizacionConcepto").innerHTML = opts;
  $("conceptosBody").innerHTML = conceptosCache.map(c => `<tr><td>${c.nombre}</td><td>${c.descripcion}</td><td>${money(c.precio)}</td><td>${c.iva}</td><td>${c.activo ? "Sí" : "No"}</td><td><button type="button" onclick="editarConcepto(${c.id})">Editar</button> <button type="button" class="danger" onclick="desactivarConcepto(${c.id})">Desactivar</button></td></tr>`).join("");
}
window.editarConcepto = id => { const c = conceptosCache.find(x => x.id === id); if (!c) return; $("conceptoId").value = c.id; $("conceptoNombre").value = c.nombre; $("conceptoDescripcion").value = c.descripcion; $("conceptoPrecio").value = c.precio; $("conceptoIva").value = c.iva; };
window.desactivarConcepto = async id => { try { await api("/api/Conceptos/" + id + "/desactivar", { method: "POST", body: "{}" }); await loadConceptos(); } catch (e) { showMsg(e.message); } };
function aplicarConcepto(selectId, subtotalId, descId) {
  const c = conceptosCache.find(x => x.id === Number($(selectId).value));
  if (!c) return;
  $(subtotalId).value = c.precio;
  $(descId).value = c.descripcion || c.nombre;
}
$("facturaConcepto").addEventListener("change", () => { aplicarConcepto("facturaConcepto", "facturaSubtotal", "facturaDescripcion"); calcFactura(); });
$("cotizacionConcepto").addEventListener("change", () => aplicarConcepto("cotizacionConcepto", "cotizacionSubtotal", "cotizacionDescripcion"));
$("conceptoForm").addEventListener("submit", async e => {
  e.preventDefault();
  const body = { nombre: $("conceptoNombre").value, descripcion: $("conceptoDescripcion").value, precio: Number($("conceptoPrecio").value), iva: Number($("conceptoIva").value || 0.16), activo: true };
  try {
    if ($("conceptoId").value) await api("/api/Conceptos/" + $("conceptoId").value, { method: "PUT", body: JSON.stringify({ id: Number($("conceptoId").value), ...body }) });
    else await api("/api/Conceptos", { method: "POST", body: JSON.stringify(body) });
    $("conceptoForm").reset(); $("conceptoId").value = "";
    await loadConceptos();
  } catch (err) { showMsg(err.message); }
});

async function loadCotizaciones() {
  const p = new URLSearchParams();
  if ($("cotizacionBuscar").value.trim()) p.set("buscar", $("cotizacionBuscar").value.trim());
  if ($("cotizacionEstado").value) p.set("estado", $("cotizacionEstado").value);
  const data = await api("/api/Cotizaciones" + (p.toString() ? "?" + p.toString() : ""));
  if (clientes.length === 0) { try { clientes = extraerItems(await api("/api/Clientes?page=1&pageSize=100&empresaId=" + empresaActual())); } catch { } }
  $("cotizacionCliente").innerHTML = clientes.map(c => `<option value="${c.id}">${c.nombre}</option>`).join("");
  $("cotizacionesBody").innerHTML = data.map(c => `<tr><td>${c.folio}</td><td>${c.cliente ? c.cliente.nombre : c.clienteId}</td><td>${c.descripcion || ""}</td><td>${money(c.total)}</td><td>${c.estado}</td><td>${isOperador() ? "" : `<button type="button" onclick="convertirCotizacion(${c.id})">Convertir a Factura</button>`}</td></tr>`).join("") || `<tr><td colspan="6">Sin cotizaciones</td></tr>`;
}
window.convertirCotizacion = async id => { try { await api("/api/Cotizaciones/" + id + "/convertir-a-factura", { method: "POST", body: "{}" }); await Promise.all([loadCotizaciones(), loadFacturas()]); showMsg("Cotización convertida a factura"); } catch (e) { showMsg(e.message); } };
$("cotizacionBuscarBtn").addEventListener("click", () => loadCotizaciones().catch(e => showMsg(e.message)));
$("cotizacionForm").addEventListener("submit", async e => {
  e.preventDefault();
  try { await api("/api/Cotizaciones", { method: "POST", body: JSON.stringify({ clienteId: Number($("cotizacionCliente").value), folio: $("cotizacionFolio").value, descripcion: $("cotizacionDescripcion").value, subtotal: Number($("cotizacionSubtotal").value) }) }); $("cotizacionForm").reset(); await loadCotizaciones(); } catch (err) { showMsg(err.message); }
});

async function cargarAbonos(facturaId) {
  const div = $("abonosDetalle");
  div.hidden = false;
  try {
    const d = await api("/api/Facturas/" + facturaId + "/abonos");
    const notas = await api("/api/Facturas/" + facturaId + "/notas-credito");
    const f = await api("/api/Facturas/" + facturaId);
    const totalNotas = notas.reduce((s, n) => s + Number(n.monto), 0);
    div.innerHTML = `<b>Abonos</b><br>Total: ${money(d.total)} · Abonado: ${money(d.abonado)} · Saldo pendiente: ${money(d.saldoPendiente)}<br><div class="progreso"><div class="progreso-barra" style="width:${Math.min(100, Math.round(d.abonado / Math.max(d.total, 1) * 100))}%"></div></div>Descuento: ${f.descuentoPorcentaje || 0}% · Notas de Crédito: ${money(totalNotas)} · Total Final: ${money(Number(f.total) - totalNotas)}<br>${notas.map(n => `<div>Nota: ${money(n.monto)} - ${n.motivo}</div>`).join("")}${isOperador() ? "" : `<div class="row wrap"><input id="abonoMonto" type="number" step="0.01" placeholder="Monto"><input id="abonoFecha" type="date"><select id="abonoMetodo"><option>Efectivo</option><option>Transferencia</option><option>Tarjeta</option></select><button type="button" onclick="registrarAbono(${facturaId})">Registrar Abono</button></div><div class="row wrap"><input id="notaMonto" type="number" step="0.01" placeholder="Nota monto"><input id="notaMotivo" placeholder="Motivo"><button type="button" onclick="crearNotaCredito(${facturaId})">Nota de Crédito</button></div>`}<div>${d.abonos.map(a => `<div>${String(a.fecha).slice(0, 10)} · ${money(a.monto)} · ${a.metodo}</div>`).join("")}</div>`;
  } catch (e) { showMsg(e.message); }
}
window.registrarAbono = async facturaId => {
  try { await api("/api/Facturas/" + facturaId + "/abonos", { method: "POST", body: JSON.stringify({ monto: Number($("abonoMonto").value), fecha: $("abonoFecha").value || null, metodo: $("abonoMetodo").value }) }); await cargarAbonos(facturaId); await loadFacturas(); } catch (e) { showMsg(e.message); }
};
window.crearNotaCredito = async facturaId => {
  try { await api("/api/Facturas/" + facturaId + "/notas-credito", { method: "POST", body: JSON.stringify({ monto: Number($("notaMonto").value), motivo: $("notaMotivo").value }) }); await cargarAbonos(facturaId); } catch (e) { showMsg(e.message); }
};

async function loadRecurrentes() {
  const data = extraerItems(await api("/api/Facturas?page=1&pageSize=100&empresaId=" + empresaActual()));
  const rec = data.filter(f => f.esRecurrente);
  $("recurrentesBody").innerHTML = rec.map(f => `<tr><td>${f.folio}</td><td>${f.cliente ? f.cliente.nombre : f.clienteId}</td><td>${money(f.total)}</td><td>${isOperador() ? "" : `<button type="button" onclick="generarSiguienteMes(${f.id})">Generar siguiente mes</button>`}</td></tr>`).join("") || `<tr><td colspan="4">Sin recurrentes activas</td></tr>`;
}
window.generarSiguienteMes = async id => { try { await api("/api/Facturas/" + id + "/generar-siguiente-mes", { method: "POST", body: "{}" }); await Promise.all([loadFacturas(), loadRecurrentes()]); } catch (e) { showMsg(e.message); } };

let agendaFacturas = [];
async function loadAgenda() {
  agendaFacturas = extraerItems(await api("/api/Facturas?page=1&pageSize=100&empresaId=" + empresaActual()));
  const hoy = new Date();
  const y = hoy.getFullYear(), m = hoy.getMonth();
  const dias = new Date(y, m + 1, 0).getDate();
  let html = `<div class="grid2">`;
  for (let d = 1; d <= dias; d++) {
    const fecha = `${y}-${String(m + 1).padStart(2, "0")}-${String(d).padStart(2, "0")}`;
    const delDia = agendaFacturas.filter(f => String(f.fechaVencimiento || "").slice(0, 10) === fecha);
    const color = delDia.some(f => f.estadoCobro === "Pagada") ? "#1F9D66" : delDia.length ? "#E63946" : "#DFE6F2";
    html += `<button type="button" style="border-color:${color}" onclick="verDiaAgenda('${fecha}')">${d}${delDia.length ? " (" + delDia.length + ")" : ""}</button>`;
  }
  $("agendaCalendario").innerHTML = html + "</div>";
}
window.verDiaAgenda = fecha => {
  const delDia = agendaFacturas.filter(f => String(f.fechaVencimiento || "").slice(0, 10) === fecha);
  $("agendaLista").innerHTML = delDia.map(f => `<div>${f.folio} · ${money(f.total)} · ${f.estadoCobro}</div>`).join("") || "Sin facturas ese día";
};
$("agendaBtn").addEventListener("click", () => loadAgenda().catch(e => showMsg(e.message)));

$("busquedaGlobal").addEventListener("input", async () => {
  const q = $("busquedaGlobal").value.trim();
  const panel = $("busquedaPanel");
  if (!q) { panel.hidden = true; return; }
  const d = await api("/api/Busqueda?q=" + encodeURIComponent(q));
  panel.hidden = false;
  $("busquedaResultados").innerHTML =
    d.clientes.map(c => `<div>Cliente: ${c.nombre} (${c.rfc})</div>`).join("") +
    d.facturas.map(f => `<div>Factura: ${f.folio} · ${money(f.total)}</div>`).join("") +
    d.cotizaciones.map(c => `<div>Cotización: ${c.folio} · ${c.estado}</div>`).join("") +
    (d.pagos || []).map(p => `<div>Pago: factura ${p.facturaId} · ${money(p.monto)} (${p.metodo})</div>`).join("") +
    (d.notas || []).map(n => `<div>Nota ${n.entidadTipo} ${n.entidadId}: ${n.texto} · ${n.usuario}</div>`).join("") || "Sin resultados";
});
document.addEventListener("keydown", e => {
  if (e.ctrlKey && e.key.toLowerCase() === "k") { e.preventDefault(); $("busquedaGlobal").focus(); }
  if (e.ctrlKey && e.key.toLowerCase() === "n") { e.preventDefault(); $("facturaFolio").focus(); }
  if (e.ctrlKey && e.key.toLowerCase() === "c") { e.preventDefault(); $("clienteNombre").focus(); }
});

$("temaBtn").addEventListener("click", () => {
  const oscuro = document.documentElement.dataset.tema !== "oscuro";
  document.documentElement.dataset.tema = oscuro ? "oscuro" : "";
  localStorage.setItem("fisca_tema", oscuro ? "oscuro" : "claro");
});
async function initRegional() {
  $("idiomaSelect").value = idiomaActual();
  $("monedaSelect").value = monedaActual();
  aplicarIdioma();
  if (isAdmin()) {
    try {
      const r = await api("/api/Admin/configuracion/regional");
      if (!localStorage.getItem("fisca_idioma")) { localStorage.setItem("fisca_idioma", r.idioma); $("idiomaSelect").value = r.idioma; }
      if (!localStorage.getItem("fisca_moneda")) { localStorage.setItem("fisca_moneda", r.moneda); $("monedaSelect").value = r.moneda; }
      aplicarIdioma();
    } catch { }
  }
}
$("idiomaSelect").addEventListener("change", async () => {
  localStorage.setItem("fisca_idioma", $("idiomaSelect").value);
  aplicarIdioma();
  if (isAdmin()) { try { await api("/api/Admin/configuracion/regional", { method: "POST", body: JSON.stringify({ idioma: $("idiomaSelect").value, moneda: monedaActual() }) }); } catch (e) { showMsg(e.message); } }
  await Promise.all([loadDashboard(), loadReportes()].map(p => p.catch(() => {})));
});
$("monedaSelect").addEventListener("change", async () => {
  localStorage.setItem("fisca_moneda", $("monedaSelect").value);
  if (isAdmin()) { try { await api("/api/Admin/configuracion/regional", { method: "POST", body: JSON.stringify({ idioma: idiomaActual(), moneda: $("monedaSelect").value }) }); } catch (e) { showMsg(e.message); } }
  await Promise.all([loadDashboard(), loadReportes()].map(p => p.catch(() => {})));
});

async function cargarEmpresaEnForm() {
  const e = await api("/api/Admin/empresa");
  $("empresaNombre").value = e.nombre || ""; $("empresaRfc").value = e.rfc || ""; $("empresaDireccion").value = e.direccion || ""; $("empresaTelefono").value = e.telefono || ""; $("empresaEmail").value = e.email || ""; $("empresaLogo").value = e.logo || "";
  validarRfcEmpresaEnVivo();
}
$("empresaBtn").addEventListener("click", async () => {
  const panel = $("empresaPanel");
  panel.hidden = !panel.hidden;
  if (!panel.hidden) {
    try { await cargarEmpresaEnForm(); }
    catch (e) { msgLocal("empresaMsg", e.message || "No se pudo cargar la empresa", false); }
  }
});
function validarRfcEmpresaEnVivo() {
  const input = $("empresaRfc");
  const ayuda = $("empresaRfcAyuda");
  const len = input.value.trim().length;
  const malo = len > 0 && (len < 12 || len > 13);
  input.classList.toggle("campo-invalido", malo);
  ayuda.hidden = !malo;
  ayuda.textContent = malo ? "RFC debe tener 12-13 caracteres (llevas " + len + ")" : "";
  return !malo && len > 0;
}
$("empresaRfc").addEventListener("input", validarRfcEmpresaEnVivo);
$("empresaGuardarBtn").addEventListener("click", async () => {
  const btn = $("empresaGuardarBtn");
  if (!$("empresaNombre").value.trim()) { msgLocal("empresaMsg", "Falta Nombre", false); return; }
  const rfcLen = $("empresaRfc").value.trim().length;
  if (rfcLen < 12 || rfcLen > 13) { validarRfcEmpresaEnVivo(); msgLocal("empresaMsg", "RFC debe tener 12-13 caracteres", false); return; }
  if (!$("empresaDireccion").value.trim()) { msgLocal("empresaMsg", "Falta Dirección", false); return; }
  const telDigitos = $("empresaTelefono").value.replace(/\D/g, "");
  if (telDigitos.length !== 10) { msgLocal("empresaMsg", "Teléfono debe tener 10 dígitos", false); return; }
  if (!emailValido($("empresaEmail").value)) { msgLocal("empresaMsg", "Email no válido", false); return; }
  const restaurar = botonGuardando(btn);
  btn.textContent = "Guardando...";
  try {
    await api("/api/Admin/empresa", { method: "PUT", body: JSON.stringify({ nombre: $("empresaNombre").value.trim(), rfc: $("empresaRfc").value.trim(), direccion: $("empresaDireccion").value.trim(), telefono: $("empresaTelefono").value.trim(), email: $("empresaEmail").value.trim(), logo: $("empresaLogo").value }) });
    try { await cargarEmpresaEnForm(); } catch { }
    await loadEmpresas().catch(() => { });
    msgLocal("empresaMsg", "Empresa guardada", true);
  } catch (e) {
    msgLocal("empresaMsg", e.message || "No se pudo guardar la empresa", false);
  } finally { restaurar(); }
});
$("empresaNuevaBtn").addEventListener("click", async () => {
  try { const r = await api("/api/Admin/empresas", { method: "POST", body: JSON.stringify({ nombre: $("empresaNombre").value || "Nueva Empresa", rfc: $("empresaRfc").value, direccion: $("empresaDireccion").value, telefono: $("empresaTelefono").value, email: $("empresaEmail").value, logo: $("empresaLogo").value }) }); localStorage.setItem("fisca_empresa", r.id); await loadEmpresas(); showMsg("Empresa creada"); } catch (e) { showMsg(e.message); }
});

$("reportePdfBtn").addEventListener("click", async () => {
  const hoy = new Date();
  const mes = Number($("reporteMes").value || (hoy.getMonth() + 1));
  const anio = Number($("reporteAnio").value || hoy.getFullYear());
  try { await descargarArchivo(`/api/Exportaciones/reporte-mensual-pdf?anio=${anio}&mes=${mes}`, "reporte-mensual.pdf"); } catch (e) { showMsg(e.message); }
});
$("imprimirClientesBtn").addEventListener("click", () => window.print());
$("imprimirFacturasBtn").addEventListener("click", () => window.print());
$("actualizarDatosBtn").addEventListener("click", async () => {
  try { await Promise.all([loadDashboard(), loadReportes(), loadClientes(), loadFacturas(), loadGraficas(), loadAlertas(), loadCobro(), loadReporteMensual(), loadCotizaciones(), loadRecurrentes(), loadAgenda()]); showMsg("Datos actualizados"); } catch (e) { showMsg(e.message); }
});

let proveedoresCache = [];
async function loadProveedores() {
  proveedoresCache = await api("/api/Proveedores");
  $("proveedoresBody").innerHTML = proveedoresCache.map(p => `<tr><td>${p.nombre}</td><td>${p.rfc}</td><td>${p.email}</td><td>${p.telefono}</td></tr>`).join("");
  if (proveedoresCache.length === 0) {
    $("gastoProveedor").innerHTML = `<option value="">No hay proveedores - crea uno en Clientes</option>`;
    $("gastoSubmitBtn").disabled = true;
  } else {
    $("gastoProveedor").innerHTML = proveedoresCache.map(p => `<option value="${p.id}">${p.nombre}</option>`).join("");
    $("gastoSubmitBtn").disabled = false;
  }
}
$("proveedorForm").addEventListener("submit", async e => { e.preventDefault(); try { await api("/api/Proveedores", { method: "POST", body: JSON.stringify({ nombre: $("proveedorNombre").value, rfc: $("proveedorRfc").value, email: $("proveedorEmail").value, telefono: $("proveedorTelefono").value }) }); $("proveedorForm").reset(); await loadProveedores(); } catch (err) { showMsg(err.message); } });

async function loadGastos() {
  const data = await api("/api/Gastos?empresaId=" + empresaActual());
  $("gastosBody").innerHTML = data.map(g => `<tr><td>${String(g.fecha).slice(0, 10)}</td><td>${g.proveedor ? g.proveedor.nombre : g.proveedorId}</td><td>${g.concepto}</td><td>${money(g.monto)}</td><td>${g.estado}</td><td>${g.estado === "Pendiente" && !isOperador() ? `<button type="button" onclick="marcarGastoPagado(${g.id})">Marcar como Pagado</button>` : ""} <button type="button" onclick="verAdjuntosComentarios('Gasto',${g.id})">Archivos/Comentarios</button></td></tr>`).join("");
  $("porPagarBody").innerHTML = data.filter(g => g.estado === "Pendiente").map(g => `<tr><td>${g.concepto}</td><td>${money(g.monto)}</td><td>${isOperador() ? "" : `<button type="button" onclick="marcarGastoPagado(${g.id})">Marcar como Pagado</button>`}</td></tr>`).join("") || `<tr><td colspan="3">Sin cuentas por pagar</td></tr>`;
  const res = await api("/api/Reportes/gastos-resumen");
  const extra = [["Total Gastos del mes", money(res.totalGastosMes)], ["Total por Pagar", money(res.totalPorPagar)], ["Utilidad (Facturado - Gastos)", money(res.utilidad)]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  if ($("flujoCajaCards")) $("flujoCajaCards").innerHTML += extra;
}
window.marcarGastoPagado = async id => { try { await api("/api/Gastos/" + id + "/marcar-pagado", { method: "POST", body: JSON.stringify({ cuentaId: null }) }); await loadGastos(); } catch (e) { showMsg(e.message); } };
function msgLocal(id, texto, ok) {
  const m = $(id);
  if (!m) return;
  m.hidden = false;
  m.textContent = texto;
  m.className = "gasto-msg " + (ok ? "gasto-ok" : "gasto-error");
  if (ok) setTimeout(() => { m.hidden = true; }, 3000);
}
function mostrarGastoMsg(texto, ok) { msgLocal("gastoMsg", texto, ok); }
function botonGuardando(btn) {
  const orig = btn.textContent;
  btn.disabled = true;
  btn.textContent = "Guardando...";
  return () => { btn.disabled = false; btn.textContent = orig; };
}
const emailValido = v => /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(String(v || "").trim());
$("gastoForm").addEventListener("submit", async e => {
  e.preventDefault();
  const btn = $("gastoSubmitBtn");
  if (!proveedoresCache || proveedoresCache.length === 0) { mostrarGastoMsg("No hay proveedores - crea uno en Clientes", false); return; }
  if (!$("gastoProveedor").value) { mostrarGastoMsg("Falta seleccionar Proveedor", false); return; }
  if (!$("gastoConcepto").value.trim()) { mostrarGastoMsg("Falta Concepto", false); return; }
  if (!Number($("gastoMonto").value)) { mostrarGastoMsg("Falta Monto", false); return; }
  if (!$("gastoCategoria").value.trim()) { mostrarGastoMsg("Falta Categoría", false); return; }
  if (!$("gastoMetodo").value.trim()) { mostrarGastoMsg("Falta Método de pago", false); return; }
  btn.disabled = true;
  const textoOrig = btn.textContent;
  btn.textContent = "Registrando...";
  try {
    await api("/api/Gastos", { method: "POST", body: JSON.stringify({ proveedorId: Number($("gastoProveedor").value), concepto: $("gastoConcepto").value.trim(), monto: Number($("gastoMonto").value), categoria: $("gastoCategoria").value.trim(), metodoPago: $("gastoMetodo").value.trim(), empresaId: empresaActual() }) });
    $("gastoForm").reset();
    await loadGastos();
    mostrarGastoMsg("Gasto registrado", true);
  } catch (err) {
    mostrarGastoMsg(err.message || "No se pudo registrar el gasto", false);
    showMsg(err.message);
  } finally {
    btn.disabled = false;
    btn.textContent = textoOrig;
  }
});

async function loadProductos() {
  const data = await api("/api/Productos");
  $("productosBody").innerHTML = data.map(p => `<tr${p.stock <= p.stockMinimo ? ' style="background:#fdecea"' : ""}><td>${p.nombre}</td><td>${p.sku}</td><td>${money(p.precio)}</td><td>${p.stock}${p.stock <= p.stockMinimo ? " ⚠ Stock bajo" : ""}</td><td>${isOperador() ? "" : `<button type="button" onclick="ajustarStock(${p.id})">Ajustar Stock</button>`}</td></tr>`).join("");
}
window.ajustarStock = async id => { const cant = Number(prompt("Cantidad a sumar (negativo resta):", "1")); const motivo = prompt("Motivo:", "Ajuste manual") || ""; try { await api("/api/Productos/" + id + "/ajustar-stock", { method: "POST", body: JSON.stringify({ cantidad: cant, motivo }) }); await loadProductos(); } catch (e) { showMsg(e.message); } };
$("productoForm").addEventListener("submit", async e => { e.preventDefault(); try { await api("/api/Productos", { method: "POST", body: JSON.stringify({ nombre: $("productoNombre").value, sku: $("productoSku").value, precio: Number($("productoPrecio").value), stock: Number($("productoStock").value), stockMinimo: Number($("productoMinimo").value) }) }); $("productoForm").reset(); await loadProductos(); } catch (err) { showMsg(err.message); } });

async function loadCuentas() {
  const cuentas = await api("/api/Cuentas");
  $("cuentasLista").innerHTML = cuentas.map(c => `<div>${c.nombre} (${c.banco}): ${money(c.saldoActual)}</div>`).join("");
  const movs = await api("/api/Movimientos");
  $("movimientosLista").innerHTML = movs.map(m => `<div>${String(m.fecha).slice(0, 10)} · ${m.descripcion} · ${money(m.monto)}</div>`).join("");
}
$("cuentaForm").addEventListener("submit", async e => { e.preventDefault(); try { await api("/api/Cuentas", { method: "POST", body: JSON.stringify({ nombre: $("cuentaNombre").value, banco: $("cuentaBanco").value, saldoInicial: Number($("cuentaSaldo").value) }) }); $("cuentaForm").reset(); await loadCuentas(); } catch (err) { showMsg(err.message); } });

async function loadEmpresas() {
  let data = [];
  try { data = await api("/api/Admin/empresas"); } catch { }
  const actual = Number(localStorage.getItem("fisca_empresa") || "1");
  $("empresaSelect").innerHTML = (data.length ? data : [{ id: 1, nombre: "FiscaBT" }]).map(e => `<option value="${e.id}" ${e.id === actual ? "selected" : ""}>${e.nombre}</option>`).join("");
}
$("empresaSelect").addEventListener("change", () => { localStorage.setItem("fisca_empresa", $("empresaSelect").value); location.reload(); });

async function loadNotificaciones() {
  const data = await api("/api/Notificaciones");
  $("alertasCount").textContent = data.filter(n => !n.leida).length;
  $("alertasLista").innerHTML = data.map(n => `<div>${n.mensaje}</div>`).join("") + `<button type="button" onclick="marcarLeidas()">Marcar todas como leídas</button>`;
}
window.marcarLeidas = async () => { try { await api("/api/Notificaciones/marcar-leidas", { method: "POST", body: "{}" }); await loadNotificaciones(); } catch (e) { showMsg(e.message); } };

window.verAdjuntosComentarios = async (tipo, id) => {
  const div = $("qrDetalle");
  div.hidden = false;
  const archivos = await api("/api/Archivos/" + tipo + "/" + id);
  const comentarios = await api("/api/Comentarios?tipo=" + encodeURIComponent(tipo) + "&id=" + id);
  div.innerHTML = `<b>Archivos</b><div>${archivos.map(a => `<div>${a.nombreArchivo} <a href="/api/Archivos/descargar/${a.id}">Descargar</a> ${isAdmin() ? `<button type="button" onclick="borrarArchivo(${a.id},'${tipo}',${id})">Eliminar</button>` : ""}</div>`).join("") || "Sin archivos"}</div><div class="row wrap"><input id="adjuntoArchivo" type="file" accept=".xml,.pdf"><button type="button" onclick="subirAdjunto('${tipo}',${id})">Subir</button></div><small>Solo .xml y .pdf, máximo 5MB</small><b>Comentarios</b><div>${comentarios.map(c => `<div>${String(c.fecha).slice(0, 19).replace("T", " ")} · ${c.usuario}: ${c.texto} ${isAdmin() ? `<button type="button" onclick="borrarComentario(${c.id},'${tipo}',${id})">Eliminar comentario</button>` : ""}</div>`).join("") || "Sin comentarios"}</div><div class="row wrap"><input id="comentarioTexto" placeholder="Escribe un comentario"><button type="button" onclick="crearComentario('${tipo}',${id})">Comentar</button></div>`;
};
window.subirAdjunto = async (tipo, id) => {
  const file = $("adjuntoArchivo").files[0]; if (!file) return;
  const form = new FormData(); form.append("archivo", file);
  const res = await fetch("/api/Archivos/" + tipo + "/" + id, { method: "POST", credentials: "same-origin", body: form });
  if (!res.ok) { showMsg(await res.text()); return; }
  verAdjuntosComentarios(tipo, id);
};
window.borrarArchivo = async (aid, tipo, id) => { try { await api("/api/Archivos/" + aid, { method: "DELETE" }); verAdjuntosComentarios(tipo, id); } catch (e) { showMsg(e.message); } };
window.crearComentario = async (tipo, id) => { try { await api("/api/Comentarios", { method: "POST", body: JSON.stringify({ tipo, entidadId: id, texto: $("comentarioTexto").value }) }); verAdjuntosComentarios(tipo, id); } catch (e) { showMsg(e.message); } };
window.borrarComentario = async (cid, tipo, id) => { try { await api("/api/Comentarios/" + cid, { method: "DELETE" }); verAdjuntosComentarios(tipo, id); } catch (e) { showMsg(e.message); } };

$("apiKeysBtn").addEventListener("click", async () => {
  const panel = $("apiKeysPanel");
  panel.hidden = !panel.hidden;
  if (!panel.hidden) {
    const keys = await api("/api/Admin/api-keys");
    $("apiKeysLista").innerHTML = keys.map(k => `<div>${k.nombre} · ${String(k.fechaCreacion).slice(0, 10)} · ${k.activa ? "Activa" : "Inactiva"}</div>`).join("");
    const webs = await api("/api/Admin/webhooks");
    $("webhooksLista").innerHTML = webs.map(w => `<div>${w.url} · ${w.evento}</div>`).join("");
  }
});
$("apiKeyCrearBtn").addEventListener("click", async () => {
  try { const r = await api("/api/Admin/api-keys", { method: "POST", body: JSON.stringify({ nombre: $("apiKeyNombre").value || "API Key" }) }); $("apiKeysLista").innerHTML = `<div>Copia tu API Key ahora: <b>${r.apiKey}</b></div>`; prompt("Copia tu API Key:", r.apiKey); } catch (e) { showMsg(e.message); }
});
$("webhookCrearBtn").addEventListener("click", async () => { try { await api("/api/Admin/webhooks", { method: "POST", body: JSON.stringify({ url: $("webhookUrl").value, evento: "factura.creada" }) }); showMsg("Webhook registrado (solo guardado)"); } catch (e) { showMsg(e.message); } });

$("subirConciliacionBtn").addEventListener("click", async () => {
  const file = $("conciliacionArchivo").files[0];
  if (!file) { showMsg("Elige un archivo CSV"); return; }
  const form = new FormData();
  form.append("archivo", file);
  try {
    const res = await fetch("/api/Conciliacion/subir-archivo", { method: "POST", credentials: "same-origin", body: form });
    if (!res.ok) throw new Error((await res.text()) || ("Error " + res.status));
    pintarConciliacion(await res.json());
    await loadDashboard();
    showMsg("");
  } catch (e) { showMsg(e.message); }
});