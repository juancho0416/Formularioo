
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using form.Services;

namespace form.Pages.Api
{
    public class KpisModel : PageModel
    {
        private readonly NotificacionService _notifService;

        public KpisModel(NotificacionService notifService)
        {
            _notifService = notifService;
        }

        public IActionResult OnGet()
        {
            int pendientesTotal = 0, aprobadasHoy = 0, rechazadasHoy = 0, notifsNoLeidas = 0;

            using (var conn = new SqliteConnection("Data Source=usuarios.db"))
            {
                conn.Open();

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
                        SELECT
                          (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado='Pendiente')
                        + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado IN ('PENDIENTE','APROBADO_PARCIAL'));
                    ";
                    pendientesTotal = Convert.ToInt32(cmd.ExecuteScalar());
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
                      SELECT
                        (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado='Aprobado' AND date(FechaRevision)=date('now'))
                      + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado='APROBADO' AND date(FechaAprobacion)=date('now'));
                    ";
                    aprobadasHoy = Convert.ToInt32(cmd.ExecuteScalar());
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = @"
                      SELECT
                        (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado='Rechazado' AND date(FechaRevision)=date('now'))
                      + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado='RECHAZADO' AND date(FechaRechazo)=date('now'));
                    ";
                    rechazadasHoy = Convert.ToInt32(cmd.ExecuteScalar());
                }
            }

            var correo = User?.Identity?.Name ?? HttpContext.Session.GetString("correo") ?? "";
            if (!string.IsNullOrWhiteSpace(correo))
            {
                notifsNoLeidas = _notifService.ContarNoLeidas(correo);
            }

            return new JsonResult(new
            {
                pendientesTotal,
                aprobadasHoy,
                rechazadasHoy,
                notifsNoLeidas
            });
        }
    }
}
