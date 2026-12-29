#pragma once
#import <AppKit/AppKit.h>

typedef struct { int kind, state, x, y, width, height; } DXCell;
__attribute__((visibility("hidden"))) NSControl *dx_make_control(DXCell cell, NSString *caption, float value);
__attribute__((visibility("hidden"))) NSControl *dx_control_at(NSView *root, NSEvent *event);
