namespace WindowsAutoClicker.Models;

public sealed class AppConfig
{
    public int Version { get; set; } = 1;
    public List<ClickerSettings> Clickers { get; set; } = new();
}
