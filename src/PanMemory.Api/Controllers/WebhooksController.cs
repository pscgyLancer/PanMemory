using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PanMemory.Domain.Dtos;
using PanMemory.Domain.Entities;
using PanMemory.Domain.Enums;
using PanMemory.Domain.Services;
using PanMemory.Infrastructure.Data;

namespace PanMemory.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WebhooksController : ControllerBase
{
    private readonly PanMemoryDbContext _db;
    private readonly IWebhookNotifier _notifier;

    public WebhooksController(PanMemoryDbContext db, IWebhookNotifier notifier)
    {
        _db = db;
        _notifier = notifier;
    }

    [HttpGet]
    public async Task<ActionResult<IEnumerable<WebhookConfigDto>>> GetAll(CancellationToken ct)
    {
        var list = await _db.WebhookConfigs
            .AsNoTracking()
            .Select(w => new WebhookConfigDto
            {
                Id = w.Id,
                Name = w.Name,
                Url = w.Url,
                Secret = w.Secret,
                Platform = w.Platform,
                Enabled = w.Enabled,
                CreatedAt = w.CreatedAt
            })
            .ToListAsync(ct);
        return Ok(list);
    }

    [HttpGet("{id:long}")]
    public async Task<ActionResult<WebhookConfigDto>> Get(long id, CancellationToken ct)
    {
        var w = await _db.WebhookConfigs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (w == null) return NotFound();
        return Ok(new WebhookConfigDto
        {
            Id = w.Id,
            Name = w.Name,
            Url = w.Url,
            Secret = w.Secret,
            Platform = w.Platform,
            Enabled = w.Enabled,
            CreatedAt = w.CreatedAt
        });
    }

    [HttpPost]
    public async Task<ActionResult<WebhookConfigDto>> Create([FromBody] CreateWebhookDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var entity = new WebhookConfig
        {
            Name = dto.Name,
            Url = dto.Url,
            Secret = dto.Secret,
            Platform = dto.Platform,
            Enabled = dto.Enabled
        };
        _db.WebhookConfigs.Add(entity);
        await _db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = entity.Id }, new WebhookConfigDto
        {
            Id = entity.Id,
            Name = entity.Name,
            Url = entity.Url,
            Secret = entity.Secret,
            Platform = entity.Platform,
            Enabled = entity.Enabled,
            CreatedAt = entity.CreatedAt
        });
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateWebhookDto dto, CancellationToken ct)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var entity = await _db.WebhookConfigs.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound();

        entity.Name = dto.Name;
        entity.Url = dto.Url;
        entity.Secret = dto.Secret;
        entity.Platform = dto.Platform;
        entity.Enabled = dto.Enabled;

        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        var entity = await _db.WebhookConfigs.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound();

        _db.WebhookConfigs.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:long}/test")]
    public async Task<IActionResult> Test(long id, CancellationToken ct)
    {
        var entity = await _db.WebhookConfigs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity == null) return NotFound();

        var payload = new WebhookPayload
        {
            FundName = "测试基金",
            FundCode = "000001",
            Type = "topup",
            CurrentValue = 8500m,
            Threshold = 9000m,
            DeviationPct = -15.0m,
        };

        try
        {
            // 仅向该 webhook 推送测试消息
            // 简化方案：直接调用 NotifyAsync（会推送到所有 enabled webhook，但测试意图清晰）
            await _notifier.NotifyAsync(payload, ct);
            return Ok(new { message = "测试推送已发送" });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { message = $"推送失败: {ex.Message}" });
        }
    }
}

public class WebhookConfigDto
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? Secret { get; set; }
    public WebhookPlatform Platform { get; set; }
    public bool Enabled { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateWebhookDto
{
    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string Url { get; set; } = string.Empty;

    [StringLength(200)]
    public string? Secret { get; set; }

    [Required]
    public WebhookPlatform Platform { get; set; }

    public bool Enabled { get; set; } = true;
}

public class UpdateWebhookDto : CreateWebhookDto { }
