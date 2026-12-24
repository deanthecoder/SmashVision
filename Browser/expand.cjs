// Code authored by Dean Edis (DeanTheCoder).
// Anyone is free to copy, modify, use, compile, or distribute this software,
// either in source code form or as a compiled binary, for any purpose.
//
// If you modify the code, please retain this copyright header,
// and consider contributing back to the repository or letting us know
// about your modifications. Your contributions are valued!
//
// THE SOFTWARE IS PROVIDED AS IS, WITHOUT WARRANTY OF ANY KIND.

const fs = require('node:fs');
const path = require('node:path');
const { brotliDecompressSync } = require('node:zlib');

const [output, ...files] = process.argv.slice(2);
fs.mkdirSync(output, { recursive: true });
for (const file of files) {
    const sprite = fs.readFileSync(file);
    if (sprite.toString('ascii', 0, 4) !== 'SVS1') throw new Error('Unknown sprite format in ' + file);
    fs.writeFileSync(path.join(output, path.basename(file)), brotliDecompressSync(sprite.subarray(4)));
}
