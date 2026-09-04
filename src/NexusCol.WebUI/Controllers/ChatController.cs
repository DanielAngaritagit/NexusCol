using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NexusCol.WebUI.Models;
using NexusCol.WebUI.Services;

namespace NexusCol.WebUI.Controllers;

[AutoValidateAntiforgeryToken]
[EnableRateLimiting("chat")]
[Route("api/chat")]
public class ChatController(ChatAssistantService chatAssistantService) : Controller
{
    [HttpPost("mensaje")]
    public async Task<IActionResult> Mensaje([FromBody] ChatMensajeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Mensaje))
            return BadRequest(new { error = "El mensaje no puede estar vacío." });

        var respuesta = await chatAssistantService.ObtenerRespuestaAsync(request, ct);
        return Ok(new ChatMensajeResponse { Respuesta = respuesta });
    }
}
