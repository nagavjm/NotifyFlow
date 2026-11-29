using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NotifyFlow.Email.Application.Interfaces;

namespace NotifyFlow.Email.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public sealed class TemplatesController : ControllerBase
{
    private readonly ITemplateService _templateService;

    public TemplatesController(ITemplateService templateService)
    {
        _templateService = templateService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EmailTemplateDto>>> GetAllActive(CancellationToken cancellationToken)
    {
        return Ok(await _templateService.GetAllActiveAsync(cancellationToken));
    }

    [HttpGet("{templateCode}/versions")]
    public async Task<ActionResult<IReadOnlyList<EmailTemplateDto>>> GetVersions(string templateCode, CancellationToken cancellationToken)
    {
        return Ok(await _templateService.GetVersionsAsync(templateCode, cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<EmailTemplateDto>> CreateVersion([FromBody] CreateTemplateRequest request, CancellationToken cancellationToken)
    {
        var actor = User.Identity?.Name ?? "Admin";
        var created = await _templateService.CreateVersionAsync(request, actor, cancellationToken);
        return Ok(created);
    }

    [HttpPost("preview")]
    public ActionResult<PreviewTemplateResponse> Preview([FromBody] PreviewTemplateRequest request)
    {
        return Ok(_templateService.Preview(request));
    }

    public sealed record SetTemplateStatusRequest(bool IsActive);

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<EmailTemplateDto>> SetStatus(Guid id, [FromBody] SetTemplateStatusRequest request, CancellationToken cancellationToken)
    {
        return Ok(await _templateService.SetActiveStatusAsync(id, request.IsActive, cancellationToken));
    }
}
