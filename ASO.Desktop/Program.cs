using Velopack;

namespace ASO.Desktop;

/// <summary>
/// Punto de entrada. Existe solo para que Velopack corra antes que WPF: cuando el instalador o
/// una actualizacion lanzan el .exe con sus argumentos (--veloapp-install, --veloapp-updated...),
/// <c>Run()</c> hace lo suyo y cierra el proceso ahi mismo, sin llegar a abrir el login.
/// En dotnet run / F5 no hace nada.
/// </summary>
public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().Run();

        if (args.Length == 1 && args[0] == "--respaldar")
        {
            Environment.ExitCode = Services.RespaldoService.ProgramadoAsync().GetAwaiter().GetResult().Codigo;
            return;
        }

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
