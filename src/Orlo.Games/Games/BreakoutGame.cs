namespace Orlo.Games.Games;

/// <summary>
/// A brick breaker, and the worked example for <see cref="IGame"/>: keyboard and pointer
/// input, a fixed-step simulation independent of frame rate, and drawing through the batched
/// <see cref="Canvas2D"/>.
/// </summary>
internal sealed class BreakoutGame : IGame
{
    // The simulation advances in fixed slices regardless of how often the browser paints, so
    // behaviour is identical on a 60Hz and a 144Hz display. Render interpolation is not worth
    // it at this step size — 240Hz is already finer than the display.
    private const double StepSeconds = 1.0 / 240.0;

    private const int Rows = 5;
    private const int Columns = 9;
    private const double PaddleSpeed = 620;
    private const double BallSpeed = 430;
    private const double BallSpeedGain = 1.03;
    private const double MaxBallSpeed = 900;
    private const int StartingLives = 3;

    private static readonly string[] RowColors =
        ["#f4685e", "#f2a65a", "#ecd06f", "#7cc6a8", "#6aa6e8"];

    private enum Phase { Ready, Playing, Lost, Won }

    private readonly record struct Brick(double X, double Y, double Width, double Height, int Row, bool Alive)
    {
        public Brick Destroyed() => this with { Alive = false };
    }

    private GameContext _context = new();
    private Brick[] _bricks = [];
    private Phase _phase = Phase.Ready;

    private double _accumulator;
    private double _layoutWidth;
    private double _layoutHeight;

    private double _paddleX;
    private double _paddleWidth;
    private double _paddleHeight;
    private double _paddleY;

    private double _ballX, _ballY, _ballVx, _ballVy, _ballRadius;

    private int _score;
    private int _lives = StartingLives;
    private double _lastPointerX = double.NaN;

    public void Initialize(GameContext context)
    {
        _context = context;
        _score = 0;
        _lives = StartingLives;
        Layout();
        ResetBall();
    }

    /// <summary>
    /// Positions everything for the current surface size. Called again whenever the surface
    /// changes size so the field reflows instead of being clipped or letterboxed.
    /// </summary>
    private void Layout()
    {
        var w = _context.Width;
        var h = _context.Height;
        _layoutWidth = w;
        _layoutHeight = h;

        _paddleWidth = Math.Clamp(w * 0.16, 60, 160);
        _paddleHeight = Math.Clamp(h * 0.025, 8, 16);
        _paddleY = h - _paddleHeight * 2.5;
        _paddleX = Math.Clamp(_paddleX <= 0 ? w / 2 : _paddleX, _paddleWidth / 2, w - _paddleWidth / 2);
        _ballRadius = Math.Clamp(Math.Min(w, h) * 0.014, 5, 11);

        BuildBricks(w, h);
    }

    private void BuildBricks(double w, double h)
    {
        // Preserve which bricks are already broken when the surface merely resizes, so a
        // resize mid-game does not hand the player a fresh wall.
        var survivors = _bricks.Length == Rows * Columns ? _bricks : null;

        var margin = w * 0.04;
        var top = h * 0.09;
        var gap = Math.Max(3, w * 0.008);
        var brickWidth = (w - margin * 2 - gap * (Columns - 1)) / Columns;
        var brickHeight = Math.Clamp(h * 0.045, 12, 26);

        var bricks = new Brick[Rows * Columns];
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var index = row * Columns + column;
                bricks[index] = new Brick(
                    X: margin + column * (brickWidth + gap),
                    Y: top + row * (brickHeight + gap),
                    Width: brickWidth,
                    Height: brickHeight,
                    Row: row,
                    Alive: survivors?[index].Alive ?? true);
            }
        }

        _bricks = bricks;
    }

    private void ResetBall()
    {
        _ballX = _paddleX;
        _ballY = _paddleY - _ballRadius - 2;
        _ballVx = 0;
        _ballVy = 0;
        _phase = Phase.Ready;
    }

    public void Update(GameTime time, InputState input)
    {
        if (Math.Abs(_context.Width - _layoutWidth) > 0.5 || Math.Abs(_context.Height - _layoutHeight) > 0.5)
        {
            Layout();
            if (_phase == Phase.Ready) ResetBall();
        }

        if (input.WasPressed(GameKey.R))
        {
            Initialize(_context);
            return;
        }

        if (_phase is Phase.Lost or Phase.Won)
        {
            if (input.WasPressed(GameKey.Space) || input.WasPressed(GameKey.Enter)) Initialize(_context);
            return;
        }

        MovePaddle(time, input);

        if (_phase == Phase.Ready)
        {
            _ballX = _paddleX;
            _ballY = _paddleY - _ballRadius - 2;

            if (input.WasPressed(GameKey.Space) || input.PointerDown)
            {
                // Always launch upwards, angled slightly so the first bounce is not a
                // vertical stalemate.
                var angle = -Math.PI / 2 + (_context.Random.NextDouble() - 0.5) * 0.6;
                _ballVx = Math.Cos(angle) * BallSpeed;
                _ballVy = Math.Sin(angle) * BallSpeed;
                _phase = Phase.Playing;
            }
            return;
        }

        // Fixed-step integration. The accumulator is capped so a long stall costs a few
        // dropped steps rather than a burst of catch-up work that stalls the page further.
        _accumulator = Math.Min(_accumulator + time.Delta, StepSeconds * 60);
        while (_accumulator >= StepSeconds)
        {
            Step(StepSeconds);
            _accumulator -= StepSeconds;
            if (_phase != Phase.Playing) break;
        }
    }

    private void MovePaddle(GameTime time, InputState input)
    {
        var axis = input.HorizontalAxis;
        if (axis != 0)
        {
            _paddleX += axis * PaddleSpeed * time.Delta;
            _lastPointerX = double.NaN;
        }
        else if (!double.IsNaN(input.PointerX))
        {
            // Only follow the pointer once it has actually moved, so resting the cursor over
            // the canvas does not fight the keyboard.
            if (double.IsNaN(_lastPointerX) || Math.Abs(input.PointerX - _lastPointerX) > 0.5)
            {
                if (!double.IsNaN(_lastPointerX)) _paddleX = input.PointerX;
                _lastPointerX = input.PointerX;
            }
        }

        _paddleX = Math.Clamp(_paddleX, _paddleWidth / 2, _context.Width - _paddleWidth / 2);
    }

    private void Step(double dt)
    {
        _ballX += _ballVx * dt;
        _ballY += _ballVy * dt;

        var width = _context.Width;

        if (_ballX - _ballRadius <= 0 && _ballVx < 0)
        {
            _ballX = _ballRadius;
            _ballVx = -_ballVx;
        }
        else if (_ballX + _ballRadius >= width && _ballVx > 0)
        {
            _ballX = width - _ballRadius;
            _ballVx = -_ballVx;
        }

        if (_ballY - _ballRadius <= 0 && _ballVy < 0)
        {
            _ballY = _ballRadius;
            _ballVy = -_ballVy;
        }

        BouncePaddle();
        BreakBrick();

        if (_ballY - _ballRadius > _context.Height)
        {
            _lives--;
            if (_lives <= 0) _phase = Phase.Lost;
            else ResetBall();
        }
    }

    private void BouncePaddle()
    {
        if (_ballVy <= 0) return;

        var left = _paddleX - _paddleWidth / 2;
        var right = _paddleX + _paddleWidth / 2;
        var ballBottom = _ballY + _ballRadius;

        if (ballBottom < _paddleY || _ballY > _paddleY + _paddleHeight) return;
        if (_ballX < left - _ballRadius || _ballX > right + _ballRadius) return;

        // Where the ball lands on the paddle sets the outgoing angle, which is what gives the
        // player aim rather than a pure reflection.
        var offset = Math.Clamp((_ballX - _paddleX) / (_paddleWidth / 2), -1, 1);
        var angle = -Math.PI / 2 + offset * (Math.PI / 3);
        var speed = Math.Min(Speed() * BallSpeedGain, MaxBallSpeed);

        _ballVx = Math.Cos(angle) * speed;
        _ballVy = Math.Sin(angle) * speed;
        _ballY = _paddleY - _ballRadius - 0.5;
    }

    private void BreakBrick()
    {
        for (var i = 0; i < _bricks.Length; i++)
        {
            var brick = _bricks[i];
            if (!brick.Alive) continue;

            var nearestX = Math.Clamp(_ballX, brick.X, brick.X + brick.Width);
            var nearestY = Math.Clamp(_ballY, brick.Y, brick.Y + brick.Height);
            var dx = _ballX - nearestX;
            var dy = _ballY - nearestY;
            if (dx * dx + dy * dy > _ballRadius * _ballRadius) continue;

            _bricks[i] = brick.Destroyed();
            _score += (Rows - brick.Row) * 10;

            // Reflect on whichever axis the ball was shallower against, which picks the face
            // it actually arrived through for every case except an exact corner hit.
            if (Math.Abs(dx) > Math.Abs(dy)) _ballVx = -_ballVx;
            else _ballVy = -_ballVy;

            var speed = Math.Min(Speed() * BallSpeedGain, MaxBallSpeed);
            var scale = speed / Speed();
            _ballVx *= scale;
            _ballVy *= scale;

            if (_bricks.All(b => !b.Alive)) _phase = Phase.Won;
            return; // At most one brick per step; the step is short enough that it is enough.
        }
    }

    private double Speed()
    {
        var speed = Math.Sqrt(_ballVx * _ballVx + _ballVy * _ballVy);
        return speed < 1 ? BallSpeed : speed;
    }

    public void Render(Canvas2D canvas)
    {
        canvas.Clear("#12141c");

        foreach (var brick in _bricks)
        {
            if (!brick.Alive) continue;
            canvas.FillStyle = RowColors[brick.Row % RowColors.Length];
            canvas.BeginPath();
            canvas.RoundRect(brick.X, brick.Y, brick.Width, brick.Height, 3);
            canvas.Fill();
        }

        canvas.FillStyle = "#e8eaf2";
        canvas.BeginPath();
        canvas.RoundRect(_paddleX - _paddleWidth / 2, _paddleY, _paddleWidth, _paddleHeight, _paddleHeight / 2);
        canvas.Fill();

        canvas.FillStyle = "#ffffff";
        canvas.FillCircle(_ballX, _ballY, _ballRadius);

        RenderHud(canvas);
    }

    private void RenderHud(Canvas2D canvas)
    {
        canvas.Font = "600 14px system-ui, sans-serif";
        canvas.TextBaseline = "top";
        canvas.FillStyle = "#8b90a3";

        canvas.TextAlign = "left";
        canvas.FillText($"Score {_score}", 12, 10);

        canvas.TextAlign = "right";
        canvas.FillText($"Lives {Math.Max(_lives, 0)}", canvas.Width - 12, 10);

        var message = _phase switch
        {
            Phase.Ready => "Space or click to launch",
            Phase.Lost => $"Game over — {_score} points. Space to play again.",
            Phase.Won => $"Cleared with {_score} points. Space to play again.",
            _ => null,
        };

        if (message is null) return;

        if (_phase is Phase.Lost or Phase.Won)
        {
            canvas.FillStyle = "rgba(18, 20, 28, 0.82)";
            canvas.FillRect(0, 0, canvas.Width, canvas.Height);
        }

        canvas.TextAlign = "center";
        canvas.TextBaseline = "middle";
        canvas.FillStyle = "#e8eaf2";
        canvas.Font = _phase == Phase.Ready
            ? "500 14px system-ui, sans-serif"
            : "600 18px system-ui, sans-serif";
        canvas.FillText(message, canvas.Width / 2, _phase == Phase.Ready ? canvas.Height * 0.62 : canvas.Height / 2);
    }
}
