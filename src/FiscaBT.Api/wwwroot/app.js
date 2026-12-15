const $ = id => document.getElementById(id);
const money = n => "$" + Number(n || 0).toLocaleString("es-MX", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
let usuarioActual = null;
const isAdmin = () => usuarioActual?.rol === "Admin";
let clientes = [];

async function api(path, options = {}) {
  const res = await fetch(path, { ...options, credentials: "same-origin", headers: { "Content-Type": "application/json", ...(options.headers || {}) } });
  if (res.status === 401) { logout(); throw new Error("Sesión expirada, entra de nuevo"); }
  if (!res.ok) throw new Error((await res.text()) || ("Error " + res.status));
  return res.status === 204 ? null : res.json();
}
function showMsg(t) { $("msg").textContent = t || ""; }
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
    await api("/api/Auth/change-password", {
      method: "POST",
      body: JSON.stringify({ currentPassword: actual, newPassword: nuevo })
    });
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
  await Promise.all([loadDashboard(), loadReportes(), loadClientes(), loadFacturas(), loadConciliacion()]);
}

async function loadDashboard() {
  const valor = $("dashboardMes").value;
  let query = "";
  if (valor) { const [anio, mes] = valor.split("-"); query = `?anio=${anio}&mes=${Number(mes)}`; }
  const d = await api("/api/Reportes/dashboard" + query);
  $("dashboardCards").innerHTML = [["Total Facturado", money(d.totalFacturado)], ["Total Comisiones", money(d.totalComisiones)], ["Total Neto", money(d.totalNeto)], ["Antifraude Rechazadas", d.totalAntifraudeRechazadas]].map(([k, v]) => `<div class="stat"><span>${k}</span><b>${v}</b></div>`).join("");
  $("topClientesBody").innerHTML = d.topClientes.map(c => `<tr><td>${c.cliente}</td><td>${c.totalFacturas}</td><td>${money(c.totalFacturado)}</td></tr>`).join("") || `<tr><td colspan="3">Sin datos</td></tr>`;
  const conc = await api("/api/Conciliacion/reporte");
  const ultimas = conc.slice(-5).reverse();
  $("ultimasConciliacionesBody").innerHTML = ultimas.map(c => {
    const clase = c.estado === "CONCILIADA" ? "conciliada" : c.estado === "DIFERENCIA MONTO" ? "diferencia" : "faltante";
    return `<tr class="${clase}"><td>${c.folio}</td><td>${money(c.diferencia)}</td><td>${c.estado}</td></tr>`;
  }).join("") || `<tr><td colspan="3">Sin conciliaciones</td></tr>`;
}
$("dashboardFiltrarBtn").addEventListener("click", () => loadDashboard().catch(e => showMsg(e.message)));
$("dashboardLimpiarBtn").addEventListener("click", () => { $("dashboardMes").value = ""; loadDashboard().catch(e => showMsg(e.message)); });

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
  const visibles = await api("/api/Clientes" + (buscar ? "?buscar=" + encodeURIComponent(buscar) : ""));
  if (!buscar) clientes = visibles;
  $("clientesBody").innerHTML = visibles.map(c => `<tr><td>${c.id}</td><td>${c.nombre}</td><td>${c.rfc}</td><td>${c.email}</td><td><button type="button" onclick="verCliente(${c.id})">Ver detalle</button> <button type="button" onclick="editarCliente(${c.id})">Editar</button> ${isAdmin() ? `<button type="button" class="danger" onclick="borrarCliente(${c.id})">Borrar</button>` : ""}</td></tr>`).join("") || `<tr><td colspan="5">Sin resultados</td></tr>`;
  $("facturaCliente").innerHTML = clientes.map(c => `<option value="${c.id}">${c.nombre}</option>`).join("");
}
$("clienteBuscarBtn").addEventListener("click", () => loadClientes().catch(e => showMsg(e.message)));
$("clienteBuscar").addEventListener("input", () => loadClientes().catch(e => showMsg(e.message)));
$("clienteLimpiarBtn").addEventListener("click", () => { $("clienteBuscar").value = ""; loadClientes().catch(e => showMsg(e.message)); });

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
    const lista = h.facturas.map(f => `<tr><td>${f.folio}</td><td>${String(f.fecha).slice(0, 10)}</td><td>${money(f.total)}</td><td>${money(f.neto)}</td></tr>`).join("");
    div.innerHTML = `<b>${h.cliente.nombre}</b> (${h.cliente.rfc})<br>Total facturado: ${money(h.totalFacturado)}<br>Total neto recibido: ${money(h.totalNetoRecibido)}<br>Cantidad de facturas: ${h.cantidadFacturas}<br>Última factura: ${h.ultimaFactura ? h.ultimaFactura.folio : "-"}<div class="table-wrap"><table><thead><tr><th>Folio</th><th>Fecha</th><th>Total</th><th>Neto</th></tr></thead><tbody>${lista}</tbody></table></div>`;
  } catch (e) { showMsg(e.message); }
};
window.editarCliente = id => { const c = clientes.find(x => x.id === id); if (!c) return; $("clienteId").value = c.id; $("clienteNombre").value = c.nombre; $("clienteRfc").value = c.rfc; $("clienteEmail").value = c.email; $("clienteCancel").hidden = false; };
$("clienteCancel").addEventListener("click", () => { $("clienteForm").reset(); $("clienteId").value = ""; $("clienteCancel").hidden = true; });
$("clienteForm").addEventListener("submit", async e => {
  e.preventDefault();
  const body = { nombre: $("clienteNombre").value, rfc: $("clienteRfc").value, email: $("clienteEmail").value };
  try {
    if ($("clienteId").value) await api("/api/Clientes/" + $("clienteId").value, { method: "PUT", body: JSON.stringify({ id: Number($("clienteId").value), ...body }) });
    else await api("/api/Clientes", { method: "POST", body: JSON.stringify(body) });
    $("clienteForm").reset(); $("clienteId").value = ""; $("clienteCancel").hidden = true;
    await Promise.all([loadClientes(), loadReportes()]); showMsg("");
  } catch (err) { showMsg(err.message); }
});
window.borrarCliente = async id => { if (!confirm("¿Borrar este cliente?")) return; try { await api("/api/Clientes/" + id, { method: "DELETE" }); await Promise.all([loadClientes(), loadFacturas(), loadReportes()]); } catch (e) { showMsg(e.message); } };

function facturaQuery() {
  const params = new URLSearchParams();
  const buscar = $("facturaBuscar").value.trim();
  if (buscar) params.set("buscar", buscar);
  if ($("facturaDesde").value) params.set("desde", $("facturaDesde").value);
  if ($("facturaHasta").value) params.set("hasta", $("facturaHasta").value);
  if ($("facturaDecision").value) params.set("decision", $("facturaDecision").value);
  const q = params.toString();
  return q ? "?" + q : "";
}

async function loadFacturas() {
  const data = await api("/api/Facturas" + facturaQuery());
  $("facturasBody").innerHTML = data.map(f => `<tr><td>${f.id}</td><td>${f.folio}</td><td>${f.cliente ? f.cliente.nombre : f.clienteId}</td><td>${money(f.subtotal)}</td><td>${money(f.iva)}</td><td>${money(f.total)}</td><td><button type="button" onclick="verFactura(${f.id})">Ver detalle</button> ${isAdmin() ? `<button type="button" class="danger" onclick="borrarFactura(${f.id})">Borrar</button>` : ""}</td></tr>`).join("") || `<tr><td colspan="7">Sin resultados</td></tr>`;
}
$("facturaFiltrarBtn").addEventListener("click", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaBuscar").addEventListener("input", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaDecision").addEventListener("change", () => loadFacturas().catch(e => showMsg(e.message)));
$("facturaLimpiarBtn").addEventListener("click", () => { $("facturaBuscar").value = ""; $("facturaDesde").value = ""; $("facturaHasta").value = ""; $("facturaDecision").value = ""; loadFacturas().catch(e => showMsg(e.message)); });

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
$("descargarPdfBtn").addEventListener("click", async () => {
  const id = $("descargarPdfBtn").dataset.facturaId;
  if (!id) return;
  try { await descargarArchivo("/api/Exportaciones/factura/" + id + "/pdf", "factura.pdf"); }
  catch (e) { showMsg(e.message); }
});
function calcFactura() { const s = Number($("facturaSubtotal").value || 0); $("facturaCalc").textContent = `IVA: ${money(s * 0.16)} · Total: ${money(s * 1.16)}`; }
$("facturaSubtotal").addEventListener("input", calcFactura);
$("facturaForm").addEventListener("submit", async e => {
  e.preventDefault();
  try { await api("/api/Facturas", { method: "POST", body: JSON.stringify({ clienteId: Number($("facturaCliente").value), folio: $("facturaFolio").value, subtotal: Number($("facturaSubtotal").value) }) }); $("facturaForm").reset(); calcFactura(); await Promise.all([loadFacturas(), loadReportes()]); showMsg(""); }
  catch (err) { showMsg(err.message); }
});

window.borrarFactura = async id => { if (!confirm("¿Borrar esta factura?")) return; try { await api("/api/Facturas/" + id, { method: "DELETE" }); await Promise.all([loadFacturas(), loadReportes()]); } catch (e) { showMsg(e.message); } };

initApp().catch(e => { $("loginError").textContent = e.message; });
window.verFactura = async id => {
  try {
    const f = await api("/api/Facturas/" + id);
    $("facturaDetalle").hidden = false;
    $("facturaDetalle").textContent = JSON.stringify(f, null, 2);
    $("descargarPdfBtn").hidden = false;
    $("descargarPdfBtn").dataset.facturaId = id;
    cargarComision(id);
    cargarAntifraude(id);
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