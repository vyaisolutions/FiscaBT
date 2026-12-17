namespace FiscaBT.Tests;

public class Fase16Tests
{
    private static string Raiz()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            var www = Path.Combine(dir.FullName, "src", "FiscaBT.Api", "wwwroot");
            if (Directory.Exists(www)) return www;
            dir = dir.Parent;
        }
        throw new DirectoryNotFoundException("No se encontró wwwroot");
    }

    [Fact]
    public void Html_TieneMenuMovilYFab()
    {
        var html = File.ReadAllText(Path.Combine(Raiz(), "index.html"));
        Assert.Contains("id=\"mainMenu\"", html);
        Assert.Contains("id=\"masMenuBtn\"", html);
        Assert.Contains("id=\"fabNueva\"", html);
        Assert.Contains("menu-btn extra", html);
    }

    [Fact]
    public void Css_TieneResponsiveSinScrollHorizontal()
    {
        var css = File.ReadAllText(Path.Combine(Raiz(), "styles.css"));
        Assert.Contains("overflow-x: hidden", css);
        Assert.Contains("min-height: 44px", css);
        Assert.Contains("@media (max-width: 480px)", css);
        Assert.Contains("#fabNueva", css);
        Assert.Contains("menu-expandida", css);
    }

    [Fact]
    public void Js_ConectaMenuMasYFab()
    {
        var js = File.ReadAllText(Path.Combine(Raiz(), "app.js"));
        Assert.Contains("masMenuBtn", js);
        Assert.Contains("fabNueva", js);
        Assert.Contains("menu-expandida", js);
    }
}
