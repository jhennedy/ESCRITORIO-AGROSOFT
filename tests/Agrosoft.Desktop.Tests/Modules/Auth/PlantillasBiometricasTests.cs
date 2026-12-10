using System.IO;
using System.Text.Json;
using Agrosoft.Desktop.Modules.Auth.Services;

namespace Agrosoft.Desktop.Tests.Modules.Auth;

public class PlantillasBiometricasTests
{
    [Fact]
    public void Guardar_ConservaLasMuestrasPorFormaYLasEntregaComoJsonParaLaPagina()
    {
        var ruta = Path.Combine(Path.GetTempPath(), $"plantillas-{Guid.NewGuid():N}.dat");
        try
        {
            var plantillas = new PlantillasBiometricasDpapi(ruta);

            plantillas.Guardar("Nuevo@Agrosoft.co", "Ana Pérez", ModoBiometrico.Rostro, [[0.1f, 0.2f], [0.3f, 0.4f]]);
            plantillas.Guardar("nuevo@agrosoft.co", "Ana Pérez", ModoBiometrico.Voz, [[1f, 2f]]);

            Assert.True(plantillas.Tiene("nuevo@agrosoft.co", ModoBiometrico.Rostro));
            Assert.True(plantillas.Tiene("nuevo@agrosoft.co", ModoBiometrico.Voz));
            Assert.False(plantillas.Tiene("nuevo@agrosoft.co", ModoBiometrico.Postura));

            using var json = JsonDocument.Parse(plantillas.ObtenerJson());
            var persona = json.RootElement.GetProperty("nuevo@agrosoft.co");
            Assert.Equal("Ana Pérez", persona.GetProperty("nombre").GetString());
            Assert.Equal(2, persona.GetProperty("muestras").GetProperty("rostro").GetArrayLength());

            // El archivo en disco va cifrado: no contiene el correo en claro.
            Assert.DoesNotContain("nuevo@agrosoft.co", File.ReadAllText(ruta));

            plantillas.Eliminar("nuevo@agrosoft.co");
            Assert.Equal("{}", plantillas.ObtenerJson());
        }
        finally
        {
            File.Delete(ruta);
        }
    }
}
