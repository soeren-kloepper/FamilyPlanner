using System.Text.Json;
using Blazored.LocalStorage;
using FamilyPlanner.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class ThemeServiceTests
{
    [Fact]
    public async Task InitializeAsync_WhenLocalStorageIsEmpty_ShouldKeepDefaultDarkMode()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new();
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);
        int eventCount = 0;
        service.OnThemeChanged += () => eventCount++;

        // Act
        await service.InitializeAsync();

        // Assert
        Assert.True(service.IsDarkMode);
        Assert.True(colors.IsDarkMode);
        Assert.Equal(0, eventCount);
        Assert.Equal(1, localStorage.GetItemCallCount);
    }

    [Fact]
    public async Task InitializeAsync_WhenLightModeIsStored_ShouldApplyLightModeAndRaiseEvent()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new();
        await localStorage.SetItemAsync(ThemeService.DarkModeStorageKey, false);
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);
        int eventCount = 0;
        service.OnThemeChanged += () => eventCount++;

        // Act
        await service.InitializeAsync();

        // Assert
        Assert.False(service.IsDarkMode);
        Assert.False(colors.IsDarkMode);
        Assert.Equal(1, eventCount);
    }

    [Fact]
    public async Task InitializeAsync_WhenDarkModeIsStored_ShouldKeepDarkModeWithoutEvent()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new();
        await localStorage.SetItemAsync(ThemeService.DarkModeStorageKey, true);
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);
        int eventCount = 0;
        service.OnThemeChanged += () => eventCount++;

        // Act
        await service.InitializeAsync();

        // Assert
        Assert.True(service.IsDarkMode);
        Assert.Equal(0, eventCount);
    }

    [Fact]
    public async Task InitializeAsync_CalledMultipleTimes_ShouldReadLocalStorageOnlyOnce()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new();
        await localStorage.SetItemAsync(ThemeService.DarkModeStorageKey, false);
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);

        // Act
        await service.InitializeAsync();
        await service.InitializeAsync();

        // Assert
        Assert.False(service.IsDarkMode);
        Assert.Equal(1, localStorage.GetItemCallCount);
    }

    [Fact]
    public async Task ToggleDarkModeAsync_ShouldSwitchModesAndPersistToLocalStorage()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new();
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);
        int eventCount = 0;
        service.OnThemeChanged += () => eventCount++;

        // Act 1: Wechsel von Dark Mode auf Light Mode
        await service.ToggleDarkModeAsync();

        // Assert 1
        Assert.False(service.IsDarkMode);
        Assert.False(await localStorage.GetItemAsync<bool?>(ThemeService.DarkModeStorageKey));
        Assert.Equal(1, eventCount);

        // Act 2: Wechsel zurück von Light Mode auf Dark Mode
        await service.ToggleDarkModeAsync();

        // Assert 2
        Assert.True(service.IsDarkMode);
        Assert.True(await localStorage.GetItemAsync<bool?>(ThemeService.DarkModeStorageKey));
        Assert.Equal(2, eventCount);
    }

    [Fact]
    public async Task SetDarkModeAsync_ShouldPersistAcrossReloadedServiceInstance()
    {
        // Arrange
        FakeLocalStorageService sharedStorage = new();
        ThemeService initialSessionService = new(new AppColors(), sharedStorage, NullLogger<ThemeService>.Instance);

        // Act: Nutzer stellt auf Light Mode um und lädt die Seite neu
        await initialSessionService.SetDarkModeAsync(false);

        AppColors reloadedColors = new();
        ThemeService reloadedSessionService = new(reloadedColors, sharedStorage, NullLogger<ThemeService>.Instance);
        await reloadedSessionService.InitializeAsync();

        // Assert
        Assert.False(reloadedSessionService.IsDarkMode);
        Assert.False(reloadedColors.IsDarkMode);
    }

    [Fact]
    public async Task InitializeAsync_WhenLocalStorageThrows_ShouldKeepDefaultDarkMode()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new() { ThrowOnRead = true };
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);

        // Act
        await service.InitializeAsync();

        // Assert
        Assert.True(service.IsDarkMode);
        Assert.True(colors.IsDarkMode);
    }

    [Fact]
    public async Task ToggleDarkModeAsync_WhenLocalStorageThrows_ShouldStillUpdateMode()
    {
        // Arrange
        AppColors colors = new();
        FakeLocalStorageService localStorage = new() { ThrowOnWrite = true };
        ThemeService service = new(colors, localStorage, NullLogger<ThemeService>.Instance);
        int eventCount = 0;
        service.OnThemeChanged += () => eventCount++;

        // Act
        await service.ToggleDarkModeAsync();

        // Assert
        Assert.False(service.IsDarkMode);
        Assert.False(colors.IsDarkMode);
        Assert.Equal(1, eventCount);
    }

    private sealed class FakeLocalStorageService : ILocalStorageService
    {
        private readonly Dictionary<string, string> _items = [];

        public bool ThrowOnRead { get; set; }
        public bool ThrowOnWrite { get; set; }
        public int GetItemCallCount { get; private set; }

        public event EventHandler<ChangingEventArgs>? Changing
        {
            add { }
            remove { }
        }

        public event EventHandler<ChangedEventArgs>? Changed
        {
            add { }
            remove { }
        }

        public ValueTask ClearAsync(CancellationToken cancellationToken = default)
        {
            _items.Clear();
            return ValueTask.CompletedTask;
        }

        public ValueTask<T?> GetItemAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            GetItemCallCount++;
            if (ThrowOnRead)
            {
                throw new InvalidOperationException("LocalStorage ist im Test nicht verfügbar.");
            }

            if (!_items.TryGetValue(key, out string? rawValue) || string.IsNullOrWhiteSpace(rawValue))
            {
                return ValueTask.FromResult(default(T?));
            }

            T? value = JsonSerializer.Deserialize<T>(rawValue);
            return ValueTask.FromResult(value);
        }

        public ValueTask<string?> GetItemAsStringAsync(string key, CancellationToken cancellationToken = default)
        {
            GetItemCallCount++;
            if (ThrowOnRead)
            {
                throw new InvalidOperationException("LocalStorage ist im Test nicht verfügbar.");
            }

            return ValueTask.FromResult(_items.TryGetValue(key, out string? value) ? value : null);
        }

        public ValueTask<string?> KeyAsync(int index, CancellationToken cancellationToken = default)
        {
            string? key = _items.Keys.ElementAtOrDefault(index);
            return ValueTask.FromResult(key);
        }

        public ValueTask<IEnumerable<string>> KeysAsync(CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<IEnumerable<string>>([.. _items.Keys]);
        }

        public ValueTask<bool> ContainKeyAsync(string key, CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult(_items.ContainsKey(key));
        }

        public ValueTask<int> LengthAsync(CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult(_items.Count);
        }

        public ValueTask RemoveItemAsync(string key, CancellationToken cancellationToken = default)
        {
            _items.Remove(key);
            return ValueTask.CompletedTask;
        }

        public ValueTask RemoveItemsAsync(IEnumerable<string> keys, CancellationToken cancellationToken = default)
        {
            foreach (string key in keys)
            {
                _items.Remove(key);
            }

            return ValueTask.CompletedTask;
        }

        public ValueTask SetItemAsync<T>(string key, T data, CancellationToken cancellationToken = default)
        {
            if (ThrowOnWrite)
            {
                throw new InvalidOperationException("Schreiben in den LocalStorage im Test fehlgeschlagen.");
            }

            string serialized = JsonSerializer.Serialize(data);
            _items[key] = serialized;
            return ValueTask.CompletedTask;
        }

        public ValueTask SetItemAsStringAsync(string key, string data, CancellationToken cancellationToken = default)
        {
            if (ThrowOnWrite)
            {
                throw new InvalidOperationException("Schreiben in den LocalStorage im Test fehlgeschlagen.");
            }

            _items[key] = data;
            return ValueTask.CompletedTask;
        }
    }
}
