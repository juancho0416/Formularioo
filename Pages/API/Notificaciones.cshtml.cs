
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using form.Services;

namespace form.Pages.Api
{
    public class NotificacionesModel : PageModel
    {
        private readonly ISolicitudesService _solicitudesService;

        public NotificacionesModel(ISolicitudesService solicitudesService)
        {
            _solicitudesService = solicitudesService;
        }

        public async Task<IActionResult> OnGetAsync()
        {
            string? usuarioCorreo = null;
            string? rol = null;

            // Preferir Claims si hay autenticación
            if (User?.Identity?.IsAuthenticated == true)
            {
                usuarioCorreo = User.Identity?.Name;
                rol = User.IsInRole("Admin") ? "Admin" : "Usuario";
            }
            else
            {
                // Si no, usar Session
                usuarioCorreo = HttpContext.Session.GetString("Correo");
                rol = HttpContext.Session.GetString("Rol");
            }

            //evita devolver 0 por falta de sesión/claims
            if (string.IsNullOrWhiteSpace(rol))
            {
                rol = "Admin";
            }

            var count = await _solicitudesService.GetPendientesCountAsync(usuarioCorreo, rol);
            return new JsonResult(new { pendientes = count });
        }
    }
}
