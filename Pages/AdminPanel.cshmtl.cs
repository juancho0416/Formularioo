
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.Sqlite;
using form.Models;
using form.Services;
using System.Collections.Generic;
using System;

namespace form.Pages
{
    public class AdminPanelModel : PageModel
    {
        private readonly NotificacionService _svc;
        private readonly AuditoriaService _auditoria;

        public AdminPanelModel(AuditoriaService auditoria, NotificacionService svc)
        {
            _auditoria = auditoria;
            _svc = svc;
        }

        // EXISTENTES
        public List<NotificacionItem> Items { get; set; } = new();
        public List<UsuarioRecord> Usuarios { get; set; } = new();
        public int NotifCount { get; private set; }
        public bool IsAdmin { get; private set; }

        [TempData] public string? StatusMessage { get; set; }

        // === NUEVO: KPIs ===
        public int PendientesTotal { get; private set; }
        public int AprobadasHoy { get; private set; }
        public int RechazadasHoy { get; private set; }
        public int NotifsNoLeidas { get; private set; }

        public void OnGet()
        {
            // Rol desde sesión (tu app usa "rol" con "Administrador")
            IsAdmin = HttpContext.Session.GetString("rol") == "Administrador";
            if (!IsAdmin)
            {
                StatusMessage = "Acceso denegado: se requiere rol Administrador.";
                return;
            }

            using var connection = new SqliteConnection("Data Source=usuarios.db");
            connection.Open();

            // === Usuarios ===
            var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT Id, Nombre, Apellido, Correo, Rol FROM Usuarios ORDER BY Id DESC;";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                Usuarios.Add(new UsuarioRecord
                {
                    Id = reader.GetInt32(0),
                    Nombre = reader.GetString(1),
                    Apellido = reader.GetString(2),
                    Correo = reader.GetString(3),
                    Rol = reader.GetString(4)
                });
            }

            // === Notificaciones para el usuario actual ===
            var correo = HttpContext.Session.GetString("correo");
            if (!string.IsNullOrWhiteSpace(correo))
            {
                Items = _svc.ObtenerParaUsuario(correo);
                NotifCount = _svc.ContarNoLeidas(correo);
            }
            else
            {
                // Si no hay correo en sesión, no consultamos Items/NotifCount
                NotifCount = 0;
            }

            // === KPIs ===
            // Pendientes totales:
            //  - SolicitudesEdicion.Estado='Pendiente'
            //  - CambiosPendientes.Estado IN ('PENDIENTE','APROBADO_PARCIAL')
            using (var kpiCmd = connection.CreateCommand())
            {
                kpiCmd.CommandText = @"
                    SELECT
                      (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado='Pendiente')
                    + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado IN ('PENDIENTE','APROBADO_PARCIAL'));
                ";
                PendientesTotal = Convert.ToInt32(kpiCmd.ExecuteScalar());
            }

            // Aprobadas hoy (UTC). Si quieres local, cambia a date('now','localtime')
            using (var kpiCmd = connection.CreateCommand())
            {
                kpiCmd.CommandText = @"
                  SELECT
                    (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado='Aprobado' AND date(FechaRevision)=date('now'))
                  + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado='APROBADO' AND date(FechaAprobacion)=date('now'));
                ";
                AprobadasHoy = Convert.ToInt32(kpiCmd.ExecuteScalar());
            }

            // Rechazadas hoy
            using (var kpiCmd = connection.CreateCommand())
            {
                kpiCmd.CommandText = @"
                  SELECT
                    (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado='Rechazado' AND date(FechaRevision)=date('now'))
                  + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado='RECHAZADO' AND date(FechaRechazo)=date('now'));
                ";
                RechazadasHoy = Convert.ToInt32(kpiCmd.ExecuteScalar());
            }

            // Notifs no leídas (usuario actual)
            NotifsNoLeidas = (!string.IsNullOrWhiteSpace(correo)) ? _svc.ContarNoLeidas(correo) : 0;
        }

        public IActionResult OnPostLeer(int id)
        {
            var correo = HttpContext.Session.GetString("correo");
            if (string.IsNullOrWhiteSpace(correo))
                return RedirectToPage("/Login");

            _svc.MarcarLeida(id, correo);
            return RedirectToPage();
        }

        public IActionResult OnPostDelete(int id)
        {
            IsAdmin = HttpContext.Session.GetString("rol") == "Administrador";
            if (!IsAdmin)
            {
                StatusMessage = "Acceso denegado: se requiere rol Administrador.";
                return RedirectToPage();
            }

            using var connection = new SqliteConnection("Data Source=usuarios.db");
            connection.Open();

            // Obtener correo y rol del usuario a eliminar
            string correoTarget = "";
            string rolTarget = "";
            using (var getCmd = connection.CreateCommand())
            {
                getCmd.CommandText = "SELECT Correo, Rol FROM Usuarios WHERE Id = $id;";
                getCmd.Parameters.AddWithValue("$id", id);
                using var reader = getCmd.ExecuteReader();
                if (!reader.Read())
                {
                    StatusMessage = $"Usuario (Id={id}) no encontrado.";
                    return RedirectToPage();
                }
                correoTarget = reader.GetString(0);
                rolTarget = reader.GetString(1);
            }

            // No borrar administradores
            if (string.Equals(rolTarget, "Administrador", StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = "No puedes eliminar cuentas con rol Administrador.";
                return RedirectToPage();
            }

            // No permitir borrar su propia cuenta
            var correoSesion = HttpContext.Session.GetString("correo") ?? string.Empty;
            if (string.Equals(correoTarget, correoSesion, StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = "No puedes eliminar tu propia cuenta.";
                return RedirectToPage();
            }

            // Borrado seguro
            using var tx = connection.BeginTransaction();
            int rowsAffected = 0;
            try
            {
                using (var delForms = connection.CreateCommand())
                {
                    delForms.Transaction = tx;
                    delForms.CommandText = "DELETE FROM Formularios WHERE Correo = $correo;";
                    delForms.Parameters.AddWithValue("$correo", correoTarget);
                    delForms.ExecuteNonQuery();
                }

                using (var delUsr = connection.CreateCommand())
                {
                    delUsr.Transaction = tx;
                    delUsr.CommandText = "DELETE FROM Usuarios WHERE Id = $id;";
                    delUsr.Parameters.AddWithValue("$id", id);
                    rowsAffected = delUsr.ExecuteNonQuery();
                }

                tx.Commit();

                if (rowsAffected > 0)
                {
                    var adminCorreo = correoSesion;
                    try { _auditoria.Registrar(adminCorreo, "ELIMINAR", "Usuario", id); } catch { }
                    StatusMessage = $"Usuario (Id={id}) eliminado correctamente.";
                }
                else
                {
                    StatusMessage = $"No se pudo eliminar el usuario (Id={id}).";
                }
            }
            catch (SqliteException ex)
            {
                tx.Rollback();
                StatusMessage = $"Error al eliminar: {ex.Message}.";
            }

            return RedirectToPage();
        }
    }
}

