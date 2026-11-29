using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class EmailsController : ControllerBase
{
    private readonly IEmailQueryService _queryService;

    public EmailsController(IEmailQueryService queryService)
    {
        _queryService = queryService;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<EmailSummaryDto>>> Search(
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] string? sourceService,
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var result = await _queryService.SearchAsync(search, status, sourceService, fromUtc, toUtc, page, pageSize, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EmailDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var result = await _queryService.GetByIdAsync(id, cancellationToken);
        return result is null ? NotFound() : Ok(result);
    }
}
