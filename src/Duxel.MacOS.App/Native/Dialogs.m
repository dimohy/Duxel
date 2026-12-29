#import <AppKit/AppKit.h>
#import <fnmatch.h>

@interface DuxelPanelOptions : NSObject <NSOpenSavePanelDelegate>
@property(nonatomic, weak) NSSavePanel *panel;
@property(nonatomic, strong) NSPopUpButton *formats;
@property(nonatomic, strong) NSArray<NSArray<NSString *> *> *groups;
@property(nonatomic, copy) NSString *extension;
@end

@implementation DuxelPanelOptions
- (void)formatChanged:(id)sender {
    [self.panel validateVisibleColumns];
}
- (BOOL)panel:(id)sender shouldEnableURL:(NSURL *)url {
    if (!self.groups.count || url.hasDirectoryPath) return YES;
    for (NSString *pattern in self.groups[MAX(0,self.formats.indexOfSelectedItem)]) {
        if ([pattern isEqualToString:@"*.*"] ||
            !fnmatch(pattern.lowercaseString.UTF8String,url.lastPathComponent.lowercaseString.UTF8String,0)) return YES;
    }
    return NO;
}
- (NSString *)panel:(id)sender userEnteredFilename:(NSString *)name confirmed:(BOOL)confirmed {
    return !confirmed || !self.extension.length || name.pathExtension.length
        ? name : [name stringByAppendingPathExtension:self.extension];
}
@end

static NSString *nextString(const char **cursor) {
    const char *start = *cursor;
    *cursor += strlen(start)+1;
    return [NSString stringWithUTF8String:start];
}

int dx_panel(void *owner, int kind, int multiple, const char *title, const char *directory, const char *suggested,
             const char *extension, const char *filters, void **result) {
    @autoreleasepool {
        *result = NULL;
        NSWindow *window = (__bridge NSWindow *)owner;
        if (!NSThread.isMainThread || !window || window.attachedSheet) return -1;
        NSOpenPanel *open = kind==1 ? nil : NSOpenPanel.openPanel;
        NSSavePanel *panel = open ?: NSSavePanel.savePanel;
        if (!panel) return -1;
        open.allowsMultipleSelection = multiple!=0;
        open.canChooseDirectories = kind==2;
        open.canChooseFiles = kind==0;
        panel.canCreateDirectories = kind!=0;
        if (title) panel.message = [NSString stringWithUTF8String:title];
        if (directory) panel.directoryURL = [NSURL fileURLWithPath:[NSString stringWithUTF8String:directory] isDirectory:YES];
        if (suggested) panel.nameFieldStringValue = [NSString stringWithUTF8String:suggested];
        DuxelPanelOptions *options = [DuxelPanelOptions new];
        options.panel = panel;
        if (extension) options.extension = [NSString stringWithUTF8String:extension];
        if (*filters) {
            options.formats = [[NSPopUpButton alloc] initWithFrame:NSMakeRect(0,0,256,28) pullsDown:NO];
            NSMutableArray *groups = [NSMutableArray array];
            while (*filters) {
                NSString *name = nextString(&filters);
                NSMenuItem *item = [[NSMenuItem alloc] initWithTitle:name action:nil keyEquivalent:@""];
                [options.formats.menu addItem:item];
                NSMutableArray *patterns = [NSMutableArray array];
                while (*filters) [patterns addObject:nextString(&filters)];
                filters++;
                [groups addObject:patterns];
            }
            options.groups = groups;
            [options.formats selectItemAtIndex:0];
            options.formats.target = options;
            options.formats.action = @selector(formatChanged:);
            panel.accessoryView = options.formats;
        }
        panel.delegate = options;
        // The Duxel session invokes this on the owner thread and completes
        // its task only after the native sheet has released the window.
        BOOL restoreFocus = window.keyWindow;
        __block NSModalResponse response = NSModalResponseContinue;
        [panel beginSheetModalForWindow:window completionHandler:^(NSModalResponse answer) { response = answer; }];
        while (response==NSModalResponseContinue) {
            NSEvent *event = [NSApp nextEventMatchingMask:NSEventMaskAny
                untilDate:[NSDate dateWithTimeIntervalSinceNow:.05] inMode:NSDefaultRunLoopMode dequeue:YES];
            if (event) [NSApp sendEvent:event];
            [NSApp updateWindows];
        }
        panel.delegate = nil;
        options.panel = nil;
        // After a sheet closes AppKit can leave the main window without a
        // key window. Never take focus from another window or application.
        if (restoreFocus && NSApp.active && window.mainWindow && window.visible && !window.miniaturized &&
                !NSApp.keyWindow && !window.attachedSheet)
            [window makeKeyWindow];
        if (response!=NSModalResponseOK) return 0;
        NSArray<NSURL *> *urls = open ? open.URLs : (panel.URL ? @[panel.URL] : @[]);
        NSMutableData *paths = [NSMutableData data];
        for (NSURL *url in urls) {
            const char *name = url.path.UTF8String;
            if (!name) return -1;
            [paths appendBytes:name length:strlen(name)+1];
        }
        if (paths.length>INT_MAX || !paths.length) return -1;
        *result = malloc(paths.length);
        if (!*result) return -1;
        memcpy(*result,paths.bytes,paths.length);
        return (int)paths.length;
    }
}
