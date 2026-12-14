// UiGpuVectorScene uses six vec4 records per command, then shared geometry and paint records.
// Canvas paths keep the original cubic curves and winding rule until rasterization at target size.
const canvas2d = (width, height) => {
    const canvas = document.createElement("canvas");
    canvas.width = width;
    canvas.height = height;
    return canvas.getContext("2d");
};

function rgba(r, g, b, a) {
    return "rgba(" + Math.round(255*r) + "," + Math.round(255*g) + "," + Math.round(255*b) + "," + a + ")";
}

function coverage(data, cmd, flags, start, count) {
    const path = new Path2D();
    if (flags & (8 | 128)) {
        for (let i = 0; i < count; ++i) {
            const j = start + i * 12;
            const shape = new Path2D();
            shape.roundRect(data[j], data[j+1], data[j+2], data[j+3], {x:data[j+4], y:data[j+5]});
            path.addPath(shape, new DOMMatrix(data.slice(j+6,j+12)));
        }
        return path;
    }
    if (flags & (16 | 64)) {
        path.rect(data[cmd], data[cmd+1], data[cmd+2]-data[cmd], data[cmd+3]-data[cmd+1]);
        if ((flags & 64) && data[start+2] > data[start] && data[start+3] > data[start+1])
            path.rect(data[start], data[start+1], data[start+2]-data[start], data[start+3]-data[start+1]);
        return path;
    }
    const dx = flags & 256 ? data[cmd+16] - data[cmd+18] : 0;
    const dy = flags & 256 ? data[cmd+17] - data[cmd+19] : 0;
    const stride = flags & 4 ? 12 : 4;
    function edges(first, n) {
        // The scene stores independent winding contributions. Close each one to a shared
        // vertical, so horizontal or culled edges need not be present in the stream.
        const anchor = data[cmd] - 1;
        for (let i=0; i<n; i++) {
            const j = first + i * stride;
            const x = data[j] + dx, y = data[j+1] + dy;
            const end = j + (stride === 12 ? 6 : 2);
            const u = data[end] + dx, v = data[end+1] + dy;
            if (stride === 4 && y === v) continue;
            path.moveTo(anchor, y);
            path.lineTo(x, y);
            if (stride === 12 && data[j+8] !== 0) {
                path.bezierCurveTo(data[j+2]+dx, data[j+3]+dy, data[j+4]+dx, data[j+5]+dy, u, v);
            } else path.lineTo(u, v);
            path.lineTo(anchor, v);
            path.closePath();
        }
    }
    if (flags & 2) {
        // The same edge occurs in all Y bands it touches. Keep its first band only.
        for (let i=0; i<count; ++i) {
            const slot = start + 4*i;
            const offset = data[slot]*4;
            const y = data[cmd+1] + (data[cmd+3]-data[cmd+1])*i/count;
            for (let k=0; k<data[slot+1]; ++k) {
                const j = offset + k*stride;
                const top = stride === 12 ? Math.min(data[j+1],data[j+3],data[j+5],data[j+7]) : Math.min(data[j+1],data[j+3]);
                if (i === 0 || top > y) edges(j,1);
            }
        }
    } else edges(start, count);
    return path;
}

function stroke(c, data, start, color) {
    c.save();
    c.transform(...data.subarray(start,start+6));
    const radius = data[start+6], n = data[start+7];
    c.lineWidth = radius * 2;
    c.strokeStyle = c.fillStyle = color;
    for (let i=0; i<n; i++) {
        const p = start + 12 + 20*i, op = data[p+8];
        c.beginPath();
        c.moveTo(data[p], data[p+1]);
        if (op === 0) {
            c.bezierCurveTo(...data.subarray(p+2,p+8));
            c.stroke();
        } else if (op === 1) {
            c.lineTo(data[p+6],data[p+7]);
            c.stroke();
        } else if (op === 2 || op === 3) {
            c.arc(data[p], data[p+1], radius, 0, Math.PI*2);
            c.fill();
        } else if (op === 7) {
            c.quadraticCurveTo(...data.subarray(p+2,p+6));
            c.stroke();
        } else if (op === 4 || op === 5) {
            c.lineTo(data[p+2],data[p+3]);
            c.lineTo(data[p+4],data[p+5]);
            if (op === 5) c.lineTo(data[p+6],data[p+7]);
            c.closePath();
            c.fill();
        }
    }
    c.restore();
}

export function rasterizeScene(data, commands, w, h, sw, sh, vw, vh, x, y, stretch, bg) {
    let c = canvas2d(w, h);
    const layers = [];
    const sx = stretch ? vw/sw : Math.min(vw/sw,vh/sh), sy = stretch ? vh/sh : sx;
    const originX = (vw-sw*sx)/2 - x, originY = (vh-sh*sy)/2 - y;
    if ((bg >>> 24) !== 0) {
        c.fillStyle = rgba((bg&255)/255, ((bg>>>8)&255)/255, ((bg>>>16)&255)/255, (bg>>>24)/255);
        c.fillRect(0,0,w,h);
    }
    for (let i=0; i<commands; ++i) {
        const cmd = i * 24;
        const end = data[cmd+23], opacity = data[cmd+22];
        if (end === 5) break; // End of the primary scene before nested subprograms.
        if (end === 1) { layers.push(c); c = canvas2d(w,h); continue; }
        if (end) {
            const child = c.canvas;
            c = layers.pop();
            c.save();
            if (end === 2) c.globalAlpha = opacity;
            else c.globalCompositeOperation = "destination-in";
            c.drawImage(child, 0,0);
            c.restore();
            continue;
        }
        const start = data[cmd+4]*4, count = data[cmd+5], kind = data[cmd+6], flags = data[cmd+7];
        c.save();
        c.setTransform(sx,0,0,sy,originX,originY);
        c.globalAlpha = opacity;
        const field = data.subarray(cmd+8,cmd+12);
        const params = data.subarray(cmd+12,cmd+16);
        let paint = rgba(...field);
        const inverse = new DOMMatrix(data.slice(cmd+16,cmd+22));
        if (kind === 1 || kind === 2) {
            const gradient = kind === 1 ? c.createLinearGradient(...field) : c.createRadialGradient(
                field[0],field[1],0,field[2],field[3],params[0]);
            for (let s=0; s<params[2]; ++s) {
                const stop = params[1]*4 + s*8;
                gradient.addColorStop(Math.max(0,Math.min(1,data[stop])),rgba(...data.subarray(stop+4,stop+8)));
            }
            paint = gradient;
        }
        if (flags & 32) stroke(c,data,start,paint);
        else {
            const path = coverage(data,cmd,flags,start,count);
            const rule = flags & (1 | 64 | 128) ? "evenodd" : "nonzero";
            if (kind === 0) {
                c.fillStyle = paint;
                c.fill(path,rule);
            } else {
                c.clip(path,rule);
                const transform = inverse.inverse();
                c.transform(transform.a,transform.b,transform.c,transform.d,transform.e,transform.f);
                if (kind === 4) {
                    const image = canvas2d(params[0],params[1]);
                    const bytes = new Uint8ClampedArray(params[0]*params[1]*4);
                    for (let j=0; j<bytes.length; ++j) bytes[j] = data[params[2]*4+j]*255;
                    image.putImageData(new ImageData(bytes,params[0],params[1]),0,0);
                    c.drawImage(image.canvas,...field);
                } else if (kind === 1 || kind === 2) {
                    c.fillStyle = paint;
                    const area = new Path2D();
                    area.addPath(path,inverse);
                    c.fill(area,rule);
                }
            }
        }
        c.restore();
    }
    return c.canvas;
}
