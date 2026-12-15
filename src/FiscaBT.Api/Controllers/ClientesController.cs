using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using FiscaBT.Api.Data;
using FiscaBT.Api.Models;

namespace FiscaBT.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ClientesController : ControllerBase
{
    private readonly FiscaDbContext _db;
    public ClientesController(FiscaDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<Cliente>>> Get()
        => await _db.Clientes.ToListAsync();

    [HttpPost]
    public async Task<ActionResult<Cliente>> Post(Cliente cliente)
    {
        _db.Clientes.Add(cliente);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = cliente.Id }, cliente);
    }
}