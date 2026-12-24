// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

import { dotnet } from './_framework/dotnet.js';
import { audio, unlock, visibility } from './audio.js';
import { controls } from './input.js';

const canvas = document.querySelector('canvas');
const status = document.querySelector('output');
const ctx = canvas.getContext('2d', {alpha:false});
const {width, height} = canvas;
const frame = ctx.createImageData(width, height);
const output = new Uint32Array(frame.data.buffer);
const title = new Image();
title.src = './SmashVision.png';
const coffee = new Image();
coffee.src = './Coffee.png';
let runtime;

// The desktop version uses Skia for these layers. The animation runs in C# on both platforms.
function image(name, address, w, h) {
    const surface = document.createElement('canvas');
    surface.width = w;
    surface.height = h;
    const c = surface.getContext('2d');
    if (name === 'title') {
        c.imageSmoothingQuality = 'high';
        c.drawImage(title, 0, 0, 420, height);
    } else if (name === 'coffee') {
        c.imageSmoothingEnabled = false;
        c.drawImage(coffee, 0, 0, w, h);
    } else {
        c.translate(2,52);
        c.rotate(-14 * Math.PI / 180);
        c.font = 'bold 12px Arial, sans-serif';
        function stamp(text, x, length, colour) {
            c.fillStyle = colour;
            const spacing = (length - c.measureText(text).width) / (text.length - 1);
            for (const ch of text) {
                c.fillText(ch, x, 0);
                x += c.measureText(ch).width + spacing;
            }
        }
        stamp("YOU'RE LIVE.", 0, 93, '#e0eeff');
        stamp('FOR NOW.', 100, 62, '#ffa345');
    }
    const pixels = c.getImageData(0,0,w,h).data;
    for (let i=0; i<pixels.length; i+=4) {
        const r = pixels[i];
        pixels[i] = pixels[i+2];
        pixels[i+2] = r;
    }
    runtime.localHeapViewU8().set(pixels, address >>> 0);
}

function fail(error) {
    console.error(error);
    status.hidden = false;
    status.textContent = 'Could not load SmashVision. Reload to try again.';
}

async function init() {
    [runtime] = await Promise.all([dotnet.create(), title.decode(), coffee.decode()]);
    runtime.setModuleImports('host', {...audio, image,
        openCoffee: url => { window.open(url, '_blank', 'noopener,noreferrer'); }
    });
    const game = (await runtime.getAssemblyExports('Browser.dll')).SmashTV.BrowserGame;
    game.Start();
    const poll = controls(game, canvas);
    const start = document.querySelector('button');
    start.disabled = false;
    start.textContent = '▶ PLAY';
    start.focus({preventScroll:true});
    start.onclick = () => {
        unlock();
        document.querySelector('section').hidden = true;
        canvas.focus();
        let last = 0;
        document.addEventListener('visibilitychange', () => {
            last = 0;
            visibility(document.hidden);
        });
        function draw(now) {
            try {
                const tick = Math.round(now * 0.06);
                if (!document.hidden && tick !== last) {
                    poll();
                    const address = game.Tick(last ? Math.min(6,tick-last)/60 : 1/60) >>> 0;
                    last = tick;
                    const pixels = new Uint32Array(runtime.localHeapViewU8().buffer, address, output.length);
                    for (let i=0; i<pixels.length; i++) {
                        const c = pixels[i];
                        output[i] = 0xff000000 | (c & 0xff00) | ((c & 255) << 16) | ((c >>> 16) & 255);
                    }
                    ctx.putImageData(frame,0,0);
                }
                requestAnimationFrame(draw);
            } catch (error) { fail(error); }
        }
        requestAnimationFrame(draw);
    };
}
init().catch(fail);
