using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Api.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PortfoliosController : ControllerBase
{
    private readonly PanMemoryDbContext _db;

    public PortfoliosController(PanMemoryDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<PortfolioDto>>> GetAll(
        [FromQuery] long? accountId,
        CancellationToken ct)
    {
        var query = _db.Portfolios.AsNoTracking();
        if (accountId.HasValue)
        {
            query = query.Where(p => p.AccountId == accountId.Value);
        }

        var list = await query
            .Select(p => new PortfolioDto
            {
                Id = p.Id,
                AccountId = p.AccountId,
                Name = p.Name,
                Description = p.Description,
                CreatedAt = p.CreatedAt
            })
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<PortfolioDto>> Get(long id, CancellationToken ct)
    {
        var portfolio = await _db.Portfolios.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (portfolio == null) return NotFound();

        return Ok(new PortfolioDto
        {
            Id = portfolio.Id,
            AccountId = portfolio.AccountId,
            Name = portfolio.Name,
            Description = portfolio.Description,
            CreatedAt = portfolio.CreatedAt
        });
    }

    [HttpPost]
    public async Task<ActionResult<PortfolioDto>> Create([FromBody] CreatePortfolioDto dto, CancellationToken ct)
    {
        var accountExists = await _db.Accounts.AnyAsync(a => a.Id == dto.AccountId, ct);
        if (!accountExists)
        {
            return BadRequest(new { message = "账户不存在" });
        }

        var portfolio = new Portfolio
        {
            AccountId = dto.AccountId,
            Name = dto.Name,
            Description = dto.Description,
            CreatedAt = DateTime.UtcNow
        };
        _db.Portfolios.Add(portfolio);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = portfolio.Id }, new PortfolioDto
        {
            Id = portfolio.Id,
            AccountId = portfolio.AccountId,
            Name = portfolio.Name,
            Description = portfolio.Description,
            CreatedAt = portfolio.CreatedAt
        });
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdatePortfolioDto dto, CancellationToken ct)
    {
        var portfolio = await _db.Portfolios.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (portfolio == null) return NotFound();

        portfolio.Name = dto.Name;
        portfolio.Description = dto.Description;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var portfolio = await _db.Portfolios.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (portfolio == null) return NotFound();

        _db.Portfolios.Remove(portfolio);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
