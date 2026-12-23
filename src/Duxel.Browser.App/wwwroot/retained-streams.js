// Retained geometry keeps its own buffers, so streams added or removed before it do not upload it again.
// A layer drawn with several revisions in one frame, such as copies under a rounded clip, has one buffer for each.
// create, capacity, write and destroy belong to the graphics API. capacity returns the size create allocates.
// With a spareLimit above zero, a spare buffer can serve any target.
export function retainedStreams({create,capacity,write,destroy,spareLimit,byteLimit = Infinity}) {
    const retained = new Map(), spares = new Map();
    const idleFrames = 8, spareFrames = 240;
    let frameId = 1, screenFrames = 0, spareBytes = 0, usedBytes = 0;
    // The result is null when the geometry would need more memory than byteLimit. The caller then streams it.
    function stream(bytes,target,geometry,low,high) {
        const length = bytes.byteLength;
        const key = geometry*4+target;
        let copies = retained.get(key);
        if (!copies) {
            if (usedBytes+capacity(length) > byteLimit) return null;
            retained.set(key,copies = {items:[],frame:0,next:0});
        }
        if (copies.frame !== frameId) {
            copies.frame = frameId;
            copies.next = 0;
        }
        const {items} = copies;
        const matches = item => item.low === low && item.high === high && item.length === length;
        let item = items[copies.next];
        // Queue writes run before the draws of this frame, so a buffer already used in it cannot change.
        if (item?.frame === frameId && !matches(item)) item = items[++copies.next];
        const hit = item !== undefined && matches(item);
        if (!hit) {
            if (!item || item.size < length) {
                const size = capacity(length);
                if (usedBytes+size-(item?.size ?? 0) > byteLimit) return null;
                if (item) {
                    destroy(item.gpu);
                    usedBytes -= item.size;
                }
                item = items[copies.next] = {gpu:takeBuffer(size),size};
                usedBytes += size;
            }
            write(item.gpu,bytes,target);
            item.low = low;
            item.high = high;
            item.length = length;
        }
        item.hit = hit;
        item.frame = frameId;
        item.screenFrame = screenFrames;
        return item;
    }
    function takeBuffer(size) {
        const spare = spares.get(size)?.pop();
        if (!spare) return create(size);
        spareBytes -= size;
        return spare.gpu;
    }
    // A popup has a new identity each time it opens. Keep the buffers of hidden layers as spares for a while,
    // so the next one also finds the bind groups made for them. Above the limit, spares are destroyed at once.
    // Frames that only update textures or paint groups do not age the layers on the screen.
    function releaseIdle() {
        if (++screenFrames % idleFrames) return;
        for (const [key,{items}] of retained) {
            for (let i=items.length-1;i>=0;i--) {
                const {gpu,size,screenFrame} = items[i];
                if (screenFrames-screenFrame <= idleFrames) continue;
                items.splice(i,1);
                usedBytes -= size;
                let list = spares.get(size);
                if (!list) spares.set(size,list = []);
                list.push({gpu,screenFrame:screenFrames});
                spareBytes += size;
            }
            if (!items.length) retained.delete(key);
        }
        for (const [size,list] of spares) {
            // The oldest spares come first.
            while (list.length && (spareBytes > spareLimit || screenFrames-list[0].screenFrame > spareFrames)) {
                destroy(list.shift().gpu);
                spareBytes -= size;
            }
            if (!list.length) spares.delete(size);
        }
    }
    function endFrame(screenDrawn) {
        frameId++;
        if (screenDrawn) releaseIdle();
    }
    function clear() {
        for (const {items} of retained.values()) for (const {gpu} of items) destroy(gpu);
        for (const list of spares.values()) for (const {gpu} of list) destroy(gpu);
        retained.clear();
        spares.clear();
        usedBytes = spareBytes = 0;
    }
    return {stream,endFrame,clear};
}
