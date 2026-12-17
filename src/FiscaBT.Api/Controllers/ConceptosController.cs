using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ConceptosController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ConceptosController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult> Get() => Ok(await _db.Conceptos.OrderBy(c => c.Nombre).ToListAsync());

    [HttpPost]
    public async Task<ActionResult> Post(Concepto concepto)
    {
        if (FiscaBT.Api.Servicios.Higiene.TieneHtml(concepto.Nombre) || FiscaBT.Api.Servicios.Higiene.TieneHtml(concepto.Descripcion))
            return BadRequest("No se permite HTML en nombre ni descripcion");
        _db.Conceptos.Add(concepto);
        await _db.SaveChangesAsync();
        return Ok(concepto);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Put(int id, Concepto concepto)
    {
        var e = await _db.Conceptos.FindAsync(id);
        if (e == null) return NotFound();
        if (FiscaBT.Api.Servicios.Higiene.TieneHtml(concepto.Nombre) || FiscaBT.Api.Servicios.Higiene.TieneHtml(concepto.Descripcion))
            return BadRequest("No se permite HTML en nombre ni descripcion");
        e.Nombre = concepto.Nombre;
        e.Descripcion = concepto.Descripcion;
        e.Precio = concepto.Precio;
        e.Iva = concepto.Iva;
        e.Activo = concepto.Activo;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id}/desactivar")]
    public async Task<IActionResult> Desactivar(int id)
    {
        var e = await _db.Conceptos.FindAsync(id);
        if (e == null) return NotFound();
        e.Activo = false;
        await _db.SaveChangesAsync();
        return Ok(e);
    }
}
