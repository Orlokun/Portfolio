// Browser half of the game host. It owns the animation-frame loop, collects input, and
// replays the draw-call buffer that .NET produces each frame.
//
// The split is deliberate: crossing into .NET is cheap but not free, so a frame costs exactly
// two boundary crossings — one call in with the input snapshot, one call out with the frame's
// draw calls — no matter how much the game draws.

const sessions = new Map();
let nextHandle = 1;

// Mirrors the Op enum in Canvas2D.cs. Order matters; keep the two in step.
const OP = {
  ClearRect: 0, FillStyle: 1, StrokeStyle: 2, LineWidth: 3, FillRect: 4, StrokeRect: 5,
  BeginPath: 6, MoveTo: 7, LineTo: 8, Arc: 9, ClosePath: 10, Fill: 11, Stroke: 12,
  Font: 13, TextAlign: 14, TextBaseline: 15, FillText: 16,
  Save: 17, Restore: 18, Translate: 19, Rotate: 20, Scale: 21, GlobalAlpha: 22, RoundRect: 23,
};

export function start(canvas, dotNetRef, keyCodes) {
  if (!canvas) return 0;

  const handle = nextHandle++;
  const keyIndex = new Map(keyCodes.map((code, i) => [code, i]));

  const session = {
    canvas,
    ctx: canvas.getContext('2d'),
    dotNetRef,
    keyIndex,
    pressed: new Set(),
    // Keys seen since the last frame was reported. A tap that starts and ends between two
    // animation frames would otherwise never be visible to the game at all.
    latched: new Set(),
    pointerX: 0,
    pointerY: 0,
    buttons: 0,
    dpr: 1,
    width: 0,
    height: 0,
    frame: 0,
    running: true,
    // Reused across frames so a steady-state game does not allocate here either.
    input: [],
  };

  // Shift and Control report distinct codes per side, but a game only cares that the modifier
  // is held, so fold the right-hand variants onto the left-hand index.
  const alias = { ShiftRight: 'ShiftLeft', ControlRight: 'ControlLeft' };

  const codeToIndex = (code) => {
    const resolved = alias[code] ?? code;
    return keyIndex.has(resolved) ? keyIndex.get(resolved) : -1;
  };

  session.onKeyDown = (e) => {
    const index = codeToIndex(e.code);
    if (index < 0) return;
    session.pressed.add(index);
    session.latched.add(index);
    // The canvas has focus, so arrows and space are the game's — not the page's scroll.
    e.preventDefault();
  };

  session.onKeyUp = (e) => {
    const index = codeToIndex(e.code);
    if (index < 0) return;
    // Only clear the physical state; the latch is cleared once the frame has read it.
    session.pressed.delete(index);
    e.preventDefault();
  };

  // Losing focus mid-press would otherwise leave the key stuck down forever.
  session.onBlur = () => {
    session.pressed.clear();
    session.latched.clear();
    session.buttons = 0;
    canvas.classList.remove('is-focused');
  };

  session.onFocus = () => canvas.classList.add('is-focused');

  const updatePointer = (e) => {
    const rect = canvas.getBoundingClientRect();
    session.pointerX = e.clientX - rect.left;
    session.pointerY = e.clientY - rect.top;
  };

  session.onPointerMove = updatePointer;

  session.onPointerDown = (e) => {
    updatePointer(e);
    session.buttons = 1;
    // A click is how the player hands keyboard control to the game.
    canvas.focus();
    e.preventDefault();
  };

  session.onPointerUp = () => { session.buttons = 0; };

  // Touch scrolling on the canvas would fight the game; let the pointer events own it.
  canvas.style.touchAction = 'none';
  canvas.tabIndex = 0;

  canvas.addEventListener('keydown', session.onKeyDown);
  canvas.addEventListener('keyup', session.onKeyUp);
  canvas.addEventListener('blur', session.onBlur);
  canvas.addEventListener('focus', session.onFocus);
  canvas.addEventListener('pointermove', session.onPointerMove);
  canvas.addEventListener('pointerdown', session.onPointerDown);
  window.addEventListener('pointerup', session.onPointerUp);

  session.resizeObserver = new ResizeObserver(() => resize(session));
  session.resizeObserver.observe(canvas);
  resize(session);

  sessions.set(handle, session);
  session.frame = requestAnimationFrame((t) => tick(handle, t));
  return handle;
}

// Backing-store size follows the device pixel ratio so the canvas is not blurry on high-DPI
// screens, while the game keeps drawing in CSS pixels.
function resize(session) {
  const rect = session.canvas.getBoundingClientRect();
  if (rect.width === 0 || rect.height === 0) return;

  const dpr = window.devicePixelRatio || 1;
  session.width = rect.width;
  session.height = rect.height;
  session.dpr = dpr;

  const backingWidth = Math.round(rect.width * dpr);
  const backingHeight = Math.round(rect.height * dpr);
  if (session.canvas.width !== backingWidth) session.canvas.width = backingWidth;
  if (session.canvas.height !== backingHeight) session.canvas.height = backingHeight;
}

function tick(handle, timestamp) {
  const session = sessions.get(handle);
  if (!session || !session.running) return;

  const input = session.input;
  input.length = 0;
  input.push(session.width, session.height, session.pointerX, session.pointerY, session.buttons);
  // Union of what is held and what was tapped since the last frame, so short presses survive.
  for (const index of session.pressed) input.push(index);
  for (const index of session.latched) {
    if (!session.pressed.has(index)) input.push(index);
  }
  session.latched.clear();

  try {
    // Synchronous by design: the frame's draw calls come back before this returns, so nothing
    // is left half-drawn when the browser composites.
    session.dotNetRef.invokeMethod('OnFrame', timestamp, input);
  } catch (error) {
    // A throwing game would otherwise throw again every frame, sixty times a second.
    console.error('orlo-games: stopping the loop after an error in the game', error);
    stop(handle);
    return;
  }

  session.frame = requestAnimationFrame((t) => tick(handle, t));
}

export function flush(handle, ops, strings) {
  const session = sessions.get(handle);
  if (!session) return;

  const ctx = session.ctx;
  // Reset per frame rather than tracking transform state across frames: it also undoes any
  // unbalanced save/translate a game may have left behind.
  ctx.setTransform(session.dpr, 0, 0, session.dpr, 0, 0);
  ctx.globalAlpha = 1;

  let i = 0;
  const n = ops.length;

  while (i < n) {
    switch (ops[i++]) {
      case OP.ClearRect: ctx.clearRect(ops[i++], ops[i++], ops[i++], ops[i++]); break;
      case OP.FillStyle: ctx.fillStyle = strings[ops[i++]]; break;
      case OP.StrokeStyle: ctx.strokeStyle = strings[ops[i++]]; break;
      case OP.LineWidth: ctx.lineWidth = ops[i++]; break;
      case OP.FillRect: ctx.fillRect(ops[i++], ops[i++], ops[i++], ops[i++]); break;
      case OP.StrokeRect: ctx.strokeRect(ops[i++], ops[i++], ops[i++], ops[i++]); break;
      case OP.BeginPath: ctx.beginPath(); break;
      case OP.MoveTo: ctx.moveTo(ops[i++], ops[i++]); break;
      case OP.LineTo: ctx.lineTo(ops[i++], ops[i++]); break;
      case OP.Arc: ctx.arc(ops[i++], ops[i++], ops[i++], ops[i++], ops[i++]); break;
      case OP.ClosePath: ctx.closePath(); break;
      case OP.Fill: ctx.fill(); break;
      case OP.Stroke: ctx.stroke(); break;
      case OP.Font: ctx.font = strings[ops[i++]]; break;
      case OP.TextAlign: ctx.textAlign = strings[ops[i++]]; break;
      case OP.TextBaseline: ctx.textBaseline = strings[ops[i++]]; break;
      case OP.FillText: ctx.fillText(strings[ops[i++]], ops[i++], ops[i++]); break;
      case OP.Save: ctx.save(); break;
      case OP.Restore: ctx.restore(); break;
      case OP.Translate: ctx.translate(ops[i++], ops[i++]); break;
      case OP.Rotate: ctx.rotate(ops[i++]); break;
      case OP.Scale: ctx.scale(ops[i++], ops[i++]); break;
      case OP.GlobalAlpha: ctx.globalAlpha = ops[i++]; break;
      case OP.RoundRect: {
        const x = ops[i++], y = ops[i++], w = ops[i++], h = ops[i++], r = ops[i++];
        // roundRect is recent enough that a fallback is still worth carrying.
        if (ctx.roundRect) ctx.roundRect(x, y, w, h, r);
        else ctx.rect(x, y, w, h);
        break;
      }
      default:
        // An unknown opcode means the rest of the buffer can no longer be read safely,
        // because operand counts are per-opcode.
        console.error('orlo-games: unknown draw opcode', ops[i - 1]);
        return;
    }
  }
}

export function focus(handle) {
  sessions.get(handle)?.canvas.focus();
}

export function stop(handle) {
  const session = sessions.get(handle);
  if (!session) return;

  session.running = false;
  cancelAnimationFrame(session.frame);
  session.resizeObserver?.disconnect();

  const canvas = session.canvas;
  canvas.removeEventListener('keydown', session.onKeyDown);
  canvas.removeEventListener('keyup', session.onKeyUp);
  canvas.removeEventListener('blur', session.onBlur);
  canvas.removeEventListener('focus', session.onFocus);
  canvas.removeEventListener('pointermove', session.onPointerMove);
  canvas.removeEventListener('pointerdown', session.onPointerDown);
  window.removeEventListener('pointerup', session.onPointerUp);

  sessions.delete(handle);
}
