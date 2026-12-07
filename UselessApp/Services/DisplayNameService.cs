using Microsoft.AspNetCore.Components.Server.ProtectedBrowserStorage;
using UselessApp.Models;

public class DisplayNameService
{
    private readonly ProtectedSessionStorage _session;

    public DisplayNameService(ProtectedSessionStorage session)
    {
        _session = session;
    }

    public string? Username { get; private set; }
    public string? DisplayName { get; private set; }
    public string? RandomDisplayName { get; private set; }
    public bool IsGoogleUser { get; private set; }

    public bool IsLoggedIn => Username != null;
    public event Action? OnChange;

    private void NotifyStateChanged() => OnChange?.Invoke();


    public async Task SetUserAsync(string username, string displayName, string randomDisplayName, bool isGoogleUser = false)
    {
        Username = username;
        DisplayName = displayName;
        RandomDisplayName = randomDisplayName;
        IsGoogleUser = isGoogleUser;

        await _session.SetAsync("username", username);
        await _session.SetAsync("displayName", displayName);
        await _session.SetAsync("randomDisplayName", randomDisplayName);
        await _session.SetAsync("isGoogleUser", isGoogleUser);

        NotifyStateChanged();
    }

    public async Task LoadUserAsync()
    {
        var usernameResult = await _session.GetAsync<string>("username");


        var displayNameResult = await _session.GetAsync<string>("displayName");


        var randomDisplayNameResult = await _session.GetAsync<string>("randomDisplayName");


        Username = usernameResult.Value;
        DisplayName = displayNameResult.Value;
        RandomDisplayName = randomDisplayNameResult.Value;
        IsGoogleUser = (await _session.GetAsync<bool>("isGoogleUser")).Value;

        NotifyStateChanged();
    }
    public async Task LogoutAsync()
    {
        Username = null;
        DisplayName = null;
        RandomDisplayName = null;
        IsGoogleUser = false;

        await _session.DeleteAsync("username");
        await _session.DeleteAsync("displayName");
        await _session.DeleteAsync("randomDisplayName");
        await _session.DeleteAsync("isGoogleUser");

        NotifyStateChanged();
    }
    public async Task SetDisplayNameAsync(string displayName, string? randomDisplayName = null)
    {
        DisplayName = displayName;

        await _session.SetAsync("displayName", displayName);
        RandomDisplayName = randomDisplayName ?? displayName;
        await _session.SetAsync("randomDisplayName", RandomDisplayName);

        NotifyStateChanged();
    }
}
