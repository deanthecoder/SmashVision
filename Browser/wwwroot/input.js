// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

const keys = {ArrowUp:'Up', ArrowDown:'Down', ArrowLeft:'Left', ArrowRight:'Right',
    Enter:'Enter', NumpadEnter:'Enter', Escape:'Escape', Space:'Space', Backspace:'Back',
    ControlLeft:'LeftCtrl', ControlRight:'LeftCtrl'};

export function controls(game, canvas) {
    const held = new Set();
    const key = e => keys[e.code] ?? (/^Key[ADNPRSWY]$/.test(e.code) ? e.code.slice(3) : null);
    const started = () => document.querySelector('section').hidden;
    window.addEventListener('keydown', e => {
        if (!started()) return;
        if (e.code === 'Enter' && (e.altKey || e.metaKey)) {
            e.preventDefault();
            if (!e.repeat) {
                const action = document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen();
                action.catch(console.warn);
            }
            return;
        }
        if (e.altKey || e.metaKey || (e.ctrlKey && key(e) !== 'LeftCtrl')) return;
        if (e.code === 'F2') {
            e.preventDefault();
            if (!e.repeat) canvas.parentElement.classList.toggle('crt');
            return;
        }
        if (!key(e)) return;
        e.preventDefault();
        if (!e.repeat) game.Input(key(e), true, false);
    });
    window.addEventListener('keyup', e => {
        if (started() && key(e)) game.Input(key(e), false, false);
    });
    let strength = 0;
    window.addEventListener('blur', () => {
        held.clear();
        strength = 0;
        if (started()) game.Clear();
    });

    function pointer(e) {
        if (e.type === 'pointerdown') canvas.setPointerCapture(e.pointerId);
        const rect = canvas.getBoundingClientRect();
        const x = (e.clientX - rect.left) * canvas.width / rect.width;
        const y = (e.clientY - rect.top) * canvas.height / rect.height;
        game.Pointer(Math.max(0,x), y, !!(e.buttons & 1));
    }
    for (const event of ['pointermove','pointerdown','pointerup'])
        canvas.addEventListener(event, pointer);
    for (const event of ['pointercancel','pointerleave','lostpointercapture'])
        canvas.addEventListener(event, e => {
            if (e.type !== 'lostpointercapture' || !canvas.matches(':hover')) game.Pointer(-1, -1, false);
        });
    canvas.oncontextmenu = e => e.preventDefault();

    function button(name, down) {
        if (down === held.has(name)) return;
        if (down) held.add(name);
        else held.delete(name);
        game.Input(name, down, true);
    }
    return () => {
        if (!document.hasFocus()) return;
        const pad = navigator.getGamepads?.().find(p => p?.mapping === 'standard');
        if (!pad && !held.size && !strength) return;
        const pressed = i => !!pad?.buttons[i]?.pressed;
        const [x,y,rx,ry] = pad?.axes ?? [0,0,0,0];
        button('Left', pressed(14) || x < -.37);
        button('Right', pressed(15) || x > .37);
        button('Up', pressed(12) || y < -.37);
        button('Down', pressed(13) || y > .37);
        button('LeftCtrl', pressed(2) || pressed(7));
        button('Enter', pressed(0));
        button('P', pressed(9));
        button('Escape', pressed(8));
        const previous = strength;
        strength = Math.hypot(rx, ry);
        if (strength > .27 && strength >= previous * .7) game.Aim(rx/strength, ry/strength);
        else if (previous) game.Aim(0,0);
    };
}
