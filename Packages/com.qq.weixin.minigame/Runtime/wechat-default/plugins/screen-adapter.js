import { isPc } from '../check-version';

// The desktop title bar and borders are outside the game's drawable area.
// Ignore transient zero-size notifications when minimizing the window.
function useWindowSize(info) {
    if (info.windowWidth > 0 && info.windowHeight > 0) {
        window.innerWidth = info.windowWidth;
        window.innerHeight = info.windowHeight;
    }
}
function refreshSize() {
    const info = wx.getWindowInfo ? wx.getWindowInfo() : wx.getSystemInfoSync();
    if (isPc) useWindowSize(info);
    else if (info.screenWidth > 0 && info.screenHeight > 0) {
        window.innerWidth = info.screenWidth;
        window.innerHeight = info.screenHeight;
    }
}
if (isPc) refreshSize();
if (wx.onWindowResize) wx.onWindowResize(useWindowSize);
if (wx.onDeviceOrientationChange) wx.onDeviceOrientationChange(refreshSize);
