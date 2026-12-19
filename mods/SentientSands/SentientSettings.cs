using Meitou.Modding;

namespace Meitou.SentientSands;

/// <summary>The port's settings (the original keeps them on its server's dashboard).</summary>
public sealed class SentientSettings
{
    [Setting("Start local server", Hint = "Launch the original Workshop server with Python on entering the game. Restart to apply.")]
    public bool AutoStart { get; set; } = true;

    [Setting("Open setup in browser", Hint = "Open the dashboard when the server has no provider configuration yet.")]
    public bool OpenDashboard { get; set; } = true;

    [Setting("Server address", Hint = "Automatic startup only applies to the default local address.")]
    public string ServerUrl { get; set; } = "http://127.0.0.1:5000/";

    [Setting("Hold the NPC while talking", Hint = "The NPC stops and stays while the chat window is open on it.")]
    public bool HoldInDialogue { get; set; } = true;

    [Setting("Radiant talks", Hint = "Your characters and nearby NPCs talk among themselves now and then (the server also switches it).")]
    public bool Radiant { get; set; } = true;

    [Setting("Hire contract package", Hint = "AI package a hired NPC's squad runs (string id; Bodyguard by default).")]
    public string HirePackage { get; set; } = "5090-gamedata.base";
}
