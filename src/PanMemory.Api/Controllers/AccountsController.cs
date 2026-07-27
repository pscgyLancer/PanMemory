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
            .Select(a => ToDto(a))
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<AccountDto>> Get(long id, CancellationToken ct)
    {
        var account = await _db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account == null) return NotFound();
        return Ok(ToDto(account));
    }

    [HttpPost]
    public async Task<ActionResult<AccountDto>> Create([FromBody] CreateAccountDto dto, CancellationToken ct)
    {
        var account = new Account { Name = dto.Name };
        _db.Accounts.Add(account);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = account.Id }, ToDto(account));
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateAccountDto dto, CancellationToken ct)
    {
        var account = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account == null) return NotFound();

        account.Name = dto.Name;
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var account = await _db.Accounts.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (account == null) return NotFound();

        // 检查是否有关联 Holding
        var hasHoldings = await _db.Holdings.AnyAsync(h => h.AccountId == id, ct);
        if (hasHoldings)
        {
            return Conflict(new { message = "账户下存在持仓，无法删除" });
        }

        _db.Accounts.Remove(account);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static AccountDto ToDto(Account a) => new()
    {
        Id = a.Id,
        Name = a.Name,
        CreatedAt = a.CreatedAt
    };
}
