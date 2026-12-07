// Catomania: sends the list of shown windows to the application. Wayland does not let applications
// enumerate the windows, KWin is the only one that knows them. The script is loaded on demand,
// reports the windows in logical coordinates and is unloaded right away.
// %SERVICE% is replaced with the D-Bus name of the running Catomania instance.
var service = "%SERVICE%";

// KWin 5 has onCurrentDesktop, KWin 6 has the desktops array only.
function isOnCurrentDesktop(window) {
    if (window.onAllDesktops) {
        return true;
    }
    if (typeof window.onCurrentDesktop === "boolean") {
        return window.onCurrentDesktop;
    }
    var current = workspace.currentDesktop;
    var desktops = window.desktops || [];
    for (var i = 0; i < desktops.length; i++) {
        if (desktops[i] === current || (current && desktops[i].id === current.id)) {
            return true;
        }
    }
    return false;
}

var windows = workspace.windowList ? workspace.windowList() : workspace.clientList();
for (var i = 0; i < windows.length; i++) {
    var window = windows[i];

    // Untitled windows are skipped like on the other platforms: they are usually invisible helpers.
    if (window.specialWindow || window.minimized || !window.caption || !isOnCurrentDesktop(window)) {
        continue;
    }
    var geometry = window.frameGeometry;
    callDBus(
        service,
        "/org/catomania/WindowsList",
        "org.catomania.WindowsList",
        "AddWindow",
        geometry.x,
        geometry.y,
        geometry.width,
        geometry.height,
        window.caption || "",
        window.pid || 0);
}
var screen = workspace.virtualScreenGeometry;
callDBus(
    service,
    "/org/catomania/WindowsList",
    "org.catomania.WindowsList",
    "SetWindowsDone",
    screen.x,
    screen.y,
    screen.width,
    screen.height);