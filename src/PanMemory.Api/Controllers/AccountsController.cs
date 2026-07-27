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
public class AccountsController : ControllerBase
{
    private readonly PanMemoryDbContext _db;

    public AccountsController(PanMemoryDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<AccountDto>>> GetAll(CancellationToken ct)
    {
        var list = await _db.Accounts
            .AsNoTracking()
            .Select(a => new AccountDto
            {
                Id = a.Id,
                Name = a.Name,
                Type = a.Type,
                CreatedAt = a.CreatedAt
            })
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<AccountDto>> Get(long id, CancellationToken ct)
    {
        var account = await _db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account == null) return NotFound();
        return Ok(new AccountDto
        {
            Id = account.Id,
            Name = account.Name,
            Type = account.Type,
            CreatedAt = account.CreatedAt
        });
    }

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create([FromBody] CreateAccountDto dto, CancellationToken ct)
    {
        var account = new Account
        {
            Name = dto.Name,
            Type = dto.Type,
            CreatedAt = DateTime.UtcNow
        };
        _db.Accounts.Add(account);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = account.Id }, new AccountDto
        {
            Id = account.Id,
            Name = account.Name,
            Type = account.Type,
            CreatedAt = account.CreatedAt
        });
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateAccountDto dto, CancellationToken ct)
    {
        var account = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account == null) return NotFound();

        account.Name = dto.Name;
        account.Type = dto.Type;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var account = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account == null) return NotFound();

        _db.Accounts.Remove(account);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
