using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PharmaWms.Application.Common.Exceptions;
using PharmaWms.Application.Common.Interfaces;
using PharmaWms.Application.DTOs;
using PharmaWms.Domain.Entities;

namespace PharmaWms.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class MaterialsController : ControllerBase
{
    private readonly IAppDbContext _db;

    public MaterialsController(IAppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<List<MaterialDto>>> GetAll(CancellationToken ct)
    {
        var list = await _db.Materials
            .AsNoTracking()
            .OrderBy(m => m.Sku)
            .Select(m => new MaterialDto(
                m.Id, m.Sku, m.Name, m.GenericName, m.Type, m.RequiredStorage,
                m.UnitOfMeasure, m.MinStockLevel, m.ReorderPoint, m.ShelfLifeDays,
                m.RequiresCoa, m.IsControlledSubstance))
            .ToListAsync(ct);

        return Ok(list);
    }

    [HttpPost]
    [Authorize(Roles = "Admin,WarehouseManager,QaOfficer")]
    public async Task<ActionResult<MaterialDto>> Create([FromBody] CreateMaterialRequest req, CancellationToken ct)
    {
        if (await _db.Materials.AnyAsync(m => m.Sku == req.Sku, ct))
            throw new DomainException($"Material SKU '{req.Sku}' already exists.", "DUPLICATE_SKU");

        var entity = new Material
        {
            Sku = req.Sku.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            GenericName = req.GenericName?.Trim(),
            Type = req.Type,
            RequiredStorage = req.RequiredStorage,
            UnitOfMeasure = req.UnitOfMeasure.Trim().ToUpperInvariant(),
            MinStockLevel = req.MinStockLevel,
            ReorderPoint = req.ReorderPoint,
            ShelfLifeDays = req.ShelfLifeDays,
            RequiresCoa = req.RequiresCoa,
            IsControlledSubstance = req.IsControlledSubstance
        };

        _db.Materials.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetAll), new MaterialDto(
            entity.Id, entity.Sku, entity.Name, entity.GenericName, entity.Type,
            entity.RequiredStorage, entity.UnitOfMeasure, entity.MinStockLevel,
            entity.ReorderPoint, entity.ShelfLifeDays, entity.RequiresCoa, entity.IsControlledSubstance));
    }
}
