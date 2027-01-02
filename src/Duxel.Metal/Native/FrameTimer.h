#pragma once
#include <errno.h>
#include <sys/event.h>
#include <unistd.h>

// One queue, owned by the render thread. A timer is only a pacing hint:
// a late wake, signal or missing descriptor must never abort a Metal frame.
enum { DXTimerNew = -1, DXTimerDisabled = -2 };

static inline int dx_timerResult(int *timer, int error) {
    if (!error || error == EINTR) return 0;
    if (*timer >= 0) close(*timer);
    *timer = DXTimerDisabled;
    return error;
}

static inline int dx_waitForFrame(int *timer, double seconds) {
    // Never hold acquisition for a stale prediction, or more than 10 ms.
    if (*timer == DXTimerDisabled || !(seconds >= .0001 && seconds <= .010)) return 0;
    if (*timer == DXTimerNew) {
        *timer = kqueue();
        if (*timer < 0) return dx_timerResult(timer, errno);
    }
    struct kevent change, event;
    int64_t ns = (int64_t)(seconds * 1e9);
    EV_SET(&change, 1, EVFILT_TIMER, EV_ADD | EV_ONESHOT, NOTE_NSECONDS | NOTE_CRITICAL, ns, NULL);
    struct timespec limit = {0, ns + 2000000};
    int count = kevent(*timer, &change, 1, &event, 1, &limit);
    if (count < 0) return dx_timerResult(timer, errno);
    if (!count) return dx_timerResult(timer, ETIMEDOUT);
    return dx_timerResult(timer, (event.flags & EV_ERROR) ? (int)event.data : 0);
}
