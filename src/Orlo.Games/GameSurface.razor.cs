using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Orlo.Games;

/// <summary>
/// Hosts a single <see cref="IGame"/> on a canvas and drives it from the browser's
/// animation frames.
/// </summary>
public partial class GameSurface : IAsyncDisposable
{
    /// <summary>The game to run. Changing it restarts on the new entry.</summary>
    [Parameter, EditorRequired] public GameEntry Game { get; set; } = default!;

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>
    /// A frame longer than this is treated as a stall — a backgrounded tab, or a slow first
    /// paint — and clamped, so the simulation never takes one huge step that moves objects
    /// straight through each other.
    /// </summary>
    private const double MaxDeltaSeconds = 0.1;

    private const string ModulePath = "./_content/Orlo.Games/orlo-games.js";

    private ElementReference _canvas;
    private IJSInProcessObjectReference? _module;
    private DotNetObjectReference<GameSurface>? _selfRef;
    private int _handle;

    private IGame? _instance;
    private GameContext _context = new();
    private readonly InputState _input = new();
    private readonly Canvas2D _canvasApi = new();

    private bool _initialized;
    private double _lastTimestamp = -1;
    private double _elapsedSeconds;
    private string? _error;
    private GameEntry? _running;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // Imported as an in-process reference so the per-frame flush can be synchronous:
            // an awaited flush would land on a later frame than the update that produced it.
            _module = (IJSInProcessObjectReference)await Js.InvokeAsync<IJSObjectReference>("import", ModulePath);
            _selfRef = DotNetObjectReference.Create(this);
        }

        // Also covers the parent swapping in a different game without disposing the component.
        if (_module is not null && !ReferenceEquals(_running, Game))
        {
            await StartAsync();
        }
    }

    private async Task StartAsync()
    {
        if (_module is null || _selfRef is null) return;

        await StopLoopAsync();

        _running = Game;
        _error = null;
        _lastTimestamp = -1;
        _elapsedSeconds = 0;
        _input.Clear();
        _context = new GameContext();
        _instance = Game.Create();

        _handle = await _module.InvokeAsync<int>("start", _canvas, _selfRef, GameKeys.Codes);
    }

    private async Task RestartAsync()
    {
        await StartAsync();
        if (_module is not null && _handle != 0)
        {
            // Put keyboard control straight back on the canvas; the player just clicked away
            // from it to press this button.
            _module.InvokeVoid("focus", _handle);
        }
        StateHasChanged();
    }

    /// <summary>
    /// Runs one frame. Called from the browser's animation-frame callback with the frame
    /// timestamp and the packed input snapshot.
    /// </summary>
    [JSInvokable]
    public void OnFrame(double timestampMs, double[] input)
    {
        if (_instance is null || _module is null) return;

        const int keysOffset = 5; // width, height, pointerX, pointerY, buttons
        var width = input.Length > 0 ? input[0] : 0;
        var height = input.Length > 1 ? input[1] : 0;

        // A zero-sized surface means the element is not laid out yet; drawing into it would
        // divide by zero in most games.
        if (width <= 0 || height <= 0) return;

        _context.Width = width;
        _context.Height = height;
        _canvasApi.Width = width;
        _canvasApi.Height = height;

        var deltaSeconds = _lastTimestamp < 0 ? 0 : (timestampMs - _lastTimestamp) / 1000.0;
        _lastTimestamp = timestampMs;
        deltaSeconds = Math.Clamp(deltaSeconds, 0, MaxDeltaSeconds);
        _elapsedSeconds += deltaSeconds;

        _input.Update(input, keysOffset);

        try
        {
            // Deferred until the surface has a real size, so a game can lay itself out
            // against final dimensions instead of guessing and rescaling on frame two.
            if (!_initialized)
            {
                _instance.Initialize(_context);
                _initialized = true;
            }

            _instance.Update(new GameTime(_elapsedSeconds, deltaSeconds), _input);

            _canvasApi.Reset();
            _instance.Render(_canvasApi);
        }
        catch (Exception ex)
        {
            // The JavaScript side stops the loop when this call throws; surface the reason
            // rather than leaving a frozen canvas with no explanation.
            _error = ex.Message;
            _instance = null;
            StateHasChanged();
            throw;
        }

        _module.InvokeVoid("flush", _handle, _canvasApi.Ops, _canvasApi.Strings);
    }

    private async Task StopLoopAsync()
    {
        if (_module is not null && _handle != 0)
        {
            try
            {
                await _module.InvokeVoidAsync("stop", _handle);
            }
            catch (JSDisconnectedException)
            {
                // The page is going away; nothing left to stop.
            }
        }

        _handle = 0;
        _initialized = false;
        _instance = null;
    }

    public async ValueTask DisposeAsync()
    {
        await StopLoopAsync();

        if (_module is not null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
            }
        }

        _selfRef?.Dispose();
    }
}
