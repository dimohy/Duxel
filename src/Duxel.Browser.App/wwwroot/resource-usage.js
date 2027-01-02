// On-demand counters beside statistics.geometry. Report logical payload, not driver allocations.
// Only resources the renderer still owns are pending. Calling delete/destroy ends that ownership.
export function resourceUsage(stats, name, owners) {
    let uploadedBytes = 0, pendingReleaseBytes = 0;
    Object.defineProperty(stats,name,{enumerable:true,configurable:true,get() {
        let count = 0, usedBytes = 0;
        for (const owner of owners.values()) if (owner.payloadBytes) {
            count++;
            usedBytes += owner.payloadBytes;
        }
        return {count,usedBytes,uploadedBytes,pendingReleaseBytes};
    }});
    return {
        texture(item,red,length) {
            item.payloadBytes = item.blockBytes || item.width*item.height*(red ? 1 : 4);
            uploadedBytes += length;
        },
        grid(item,[w,h,d,x,y,z]) {
            // Far samplers can alias the near textures. Count each real cell once.
            item.payloadBytes = 14*(w*h*d+x*y*z);
        },
        upload(length) { uploadedBytes += length; },
        retire(item) { pendingReleaseBytes += item.payloadBytes || 0; },
        released() { pendingReleaseBytes = 0; }
    };
}
