
using Microsoft.Data.Sqlite;

namespace form.Services
{
    public class SolicitudesService : ISolicitudesService
    {
        private readonly string _connString;

        public SolicitudesService(IConfiguration config)
        {
            _connString = config.GetConnectionString("Default")
                ?? "Data Source=usuarios.db";
        }

        public async Task<int> GetPendientesCountAsync(string? usuarioCorreo, string? rol)
        {
            // Nota: Estados exactos según tu esquema
            //  - SolicitudesEdicion.Estado = 'Pendiente'
            //  - CambiosPendientes.Estado  = 'PENDIENTE'
            var esAdmin = !string.IsNullOrWhiteSpace(rol) &&
                          rol.Equals("Admin", StringComparison.OrdinalIgnoreCase);

            using var conn = new SqliteConnection(_connString);
            await conn.OpenAsync();

            // Construimos dos consultas (una por tabla), con o sin filtro de usuario
            var cmd = conn.CreateCommand();

            if (esAdmin)
            {
                cmd.CommandText = @"
                    SELECT
                        (SELECT COUNT(*) FROM SolicitudesEdicion WHERE Estado = 'Pendiente')
                      + (SELECT COUNT(*) FROM CambiosPendientes  WHERE Estado = 'PENDIENTE')
                    AS TotalPendientes;
                ";
            }
            else
            {
                cmd.CommandText = @"
                    SELECT
                        (SELECT COUNT(*) FROM SolicitudesEdicion
                          WHERE Estado = 'Pendiente' AND PropuestoPor = @Correo)
                      + (SELECT COUNT(*) FROM CambiosPendientes
                          WHERE Estado = 'PENDIENTE' AND UsuarioSolicitante = @Correo)
                    AS TotalPendientes;
                ";
                cmd.Parameters.AddWithValue("@Correo", usuarioCorreo ?? string.Empty);
            }

            var result = await cmd.ExecuteScalarAsync();
            var total = 0;
            if (result != null && int.TryParse(result.ToString(), out var parsed))
                total = parsed;

            if (total < 0) total = 0;
            return total;
        }
    }
}
