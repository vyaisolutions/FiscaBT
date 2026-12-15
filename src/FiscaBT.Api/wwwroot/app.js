const $ = id => document.getElementById(id);
const money = n => "$" + Number(n || 0).toLocaleString("es-MX", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const token = () => localStorage.getItem("fisca_token");
const isAdmin = () => localStorage.getItem("fisca_rol") === "Admin";
let clientes = [];

async function api(path, options = {}) {
  const res = await fetch(path, { ...options, headers: { "Content-Type": "application/json", ...(token() ? { Authorization: "Bearer " + token() } : {}), ...(options.headers || {}) } });
  if (res.status === 401) { logout(); throw new Error("Sesión expirada, entra de nuevo"); }
  if (!res.ok) throw new Error((await res.text()) || ("Error " + res.status));
  return res.status === 204 ? null : res.json();
}
function showMsg(t) { $("msg").textContent = t || ""; }
function logout() { localStorage.removeItem("fisca_token"); localStorage.removeItem("fisca_rol"); localStorage.removeItem("fisca_user"); location.reload(); }

$("loginForm").addEventListener("submit", async e => {
  e.preventDefault(); $("loginError").textContent = "";
  try {
    const data = await fetch("/api/Auth/login", { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ email: $("loginEmail").value, password: $("loginPassword").value }) }).then(async r => { if (!r.ok) throw new Error(await r.text()); return r.json(); });
    localStorage.setItem("fisca_token", data.token); localStorage.setItem("fisca_rol", data.rol); localStorage.setItem("fisca_user", data.nombre + " · " + data.email + " · " + data.rol);
    await initApp();
  } catch (err) { $("loginError").textContent = err.message; }
});
$("logoutBtn").addEventListener("click", logout);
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
  if (!token()) { mostrarLogin(); return; }
  mostrarDashboard();
  $("userInfo").textContent = localStorage.getItem("fisca_user") || "";
  $("adminTools").style.display = isAdmin() ? "flex" : "none";
  $("adminTools").hidden = !isAdmin();
  await Promise.all([loadReportes(), loadClientes(), loadFacturas()]);
}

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
  clientes = await api("/api/Clientes");
  $("clientesBody").innerHTML = clientes.map(c => `<tr><td>${c.id}</td><td>${c.nombre}</td><td>${c.rfc}</td><td>${c.email}</td><td><button type="button" onclick="editarCliente(${c.id})">Editar</button> ${isAdmin() ? `<button type="button" class="danger" onclick="borrarCliente(${c.id})">Borrar</button>` : ""}</td></tr>`).join("");
  $("facturaCliente").innerHTML = clientes.map(c => `<option value="${c.id}">${c.nombre}</option>`).join("");
}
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

async function loadFacturas() {
  const data = await api("/api/Facturas");
  $("facturasBody").innerHTML = data.map(f => `<tr><td>${f.id}</td><td>${f.folio}</td><td>${f.cliente ? f.cliente.nombre : f.clienteId}</td><td>${money(f.subtotal)}</td><td>${money(f.iva)}</td><td>${money(f.total)}</td><td><button type="button" onclick="verFactura(${f.id})">Ver detalle</button> ${isAdmin() ? `<button type="button" class="danger" onclick="borrarFactura(${f.id})">Borrar</button>` : ""}</td></tr>`).join("");
}
function calcFactura() { const s = Number($("facturaSubtotal").value || 0); $("facturaCalc").textContent = `IVA: ${money(s * 0.16)} · Total: ${money(s * 1.16)}`; }
$("facturaSubtotal").addEventListener("input", calcFactura);
$("facturaForm").addEventListener("submit", async e => {
  e.preventDefault();
  try { await api("/api/Facturas", { method: "POST", body: JSON.stringify({ clienteId: Number($("facturaCliente").value), folio: $("facturaFolio").value, subtotal: Number($("facturaSubtotal").value) }) }); $("facturaForm").reset(); calcFactura(); await Promise.all([loadFacturas(), loadReportes()]); showMsg(""); }
  catch (err) { showMsg(err.message); }
});
window.verFactura = async id => { try { const f = await api("/api/Facturas/" + id); $("facturaDetalle").hidden = false; $("facturaDetalle").textContent = JSON.stringify(f, null, 2); } catch (e) { showMsg(e.message); } };
window.borrarFactura = async id => { if (!confirm("¿Borrar esta factura?")) return; try { await api("/api/Facturas/" + id, { method: "DELETE" }); await Promise.all([loadFacturas(), loadReportes()]); } catch (e) { showMsg(e.message); } };

initApp().catch(e => { $("loginError").textContent = e.message; });
