using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PanMemory.Domain.Services;

namespace PanMemory.Api.Controllers;

[ApiController]
[Route("api/ai")]
[Authorize]
public class AiController : ControllerBase
{
    private readonly IAiService _aiService;

    public AiController(IAiService aiService)
    {
        _aiService = aiService;
    }

    [HttpPost("chat")]
    public async Task<IActionResult> Chat([FromBody] AiChatRequest dto, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Message))
        {
            return BadRequest(new { message = "消息不能为空" });
        }

        var reply = await _aiService.ChatAsync(dto.Message, ct);
        return Ok(new { reply });
    }

    [HttpPost("advice")]
    public async Task<IActionResult> Advice(CancellationToken ct)
    {
        var reply = await _aiService.GetDailyAdviceAsync(ct);
        return Ok(new { reply });
    }

    [HttpPost("review")]
    public async Task<IActionResult> Review(CancellationToken ct)
    {
        var reply = await _aiService.GetDailyReviewAsync(ct);
        return Ok(new { reply });
    }
}

public class AiChatRequest
{
    public string Message { get; set; } = string.Empty;
}
