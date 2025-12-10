
namespace form.Services
{
    public interface ISolicitudesService
    {
        Task<int> GetPendientesCountAsync(string? usuarioCorreo, string? rol);
    }
}
