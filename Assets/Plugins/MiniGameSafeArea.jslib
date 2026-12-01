mergeInto(LibraryManager.library, {
    RentPool_GetHostSafeArea: function (leftPtr, bottomPtr, rightPtr, topPtr) {
        var host = typeof wx !== 'undefined' ? wx : (typeof tt !== 'undefined' ? tt : null);
        if (!host) return 0;

        var info;
        try {
            if (typeof host.getWindowInfo === 'function') info = host.getWindowInfo();
        } catch (error) {
            // Older mini-game runtimes may only expose getSystemInfoSync.
        }
        if (!info || !(info.screenWidth > 0 && info.screenHeight > 0)) {
            try {
                if (typeof host.getSystemInfoSync === 'function') info = host.getSystemInfoSync();
            } catch (error) {
                return 0;
            }
        }
        if (!info || !(info.screenWidth > 0 && info.screenHeight > 0)) return 0;

        var width = info.screenWidth;
        var height = info.screenHeight;
        var area = info.safeArea;
        var hasArea = area && area.right > area.left && area.bottom > area.top;
        var left = hasArea ? area.left : 0;
        var right = hasArea ? area.right : width;
        var top = hasArea ? area.top : 0;
        var bottom = hasArea ? area.bottom : height;
        if (info.statusBarHeight > top && info.statusBarHeight < bottom)
            top = info.statusBarHeight;

        try {
            if (typeof host.getMenuButtonBoundingClientRect === 'function') {
                var menu = host.getMenuButtonBoundingClientRect();
                if (menu && menu.right > menu.left && menu.bottom > menu.top && menu.bottom < bottom)
                    top = Math.max(top, menu.bottom);
            }
        } catch (error) {
            // The safe area is still usable when the menu bounds are unavailable.
        }

        // The mini-game canvas spans the logical screen. Unity anchors use an upward Y axis.
        var xMin = Math.max(0, left / width);
        var xMax = Math.min(1, right / width);
        var yMin = Math.max(0, 1 - bottom / height);
        var yMax = Math.min(1, 1 - top / height);
        if (!(xMax > xMin && yMax > yMin)) return 0;

        HEAPF32[leftPtr >>> 2] = xMin;
        HEAPF32[bottomPtr >>> 2] = yMin;
        HEAPF32[rightPtr >>> 2] = xMax;
        HEAPF32[topPtr >>> 2] = yMax;
        return 1;
    },

    // CommonUI 版本：抖音（tt）优先，微信（wx）兜底，供框架层的 UISafeArea 使用。
    // 必须把右上角胶囊按钮的 bottom 算进顶部内缩，否则顶栏内容会被胶囊压住。
    CommonUI_GetHostSafeArea: function (leftPtr, bottomPtr, rightPtr, topPtr) {
        var host = typeof tt !== 'undefined' ? tt : (typeof wx !== 'undefined' ? wx : null);
        if (!host) return 0;

        var info;
        try {
            if (typeof host.getWindowInfo === 'function') info = host.getWindowInfo();
        } catch (error) {
            // 老版本运行时只有 getSystemInfoSync。
        }
        if (!info || !(info.screenWidth > 0 && info.screenHeight > 0)) {
            try {
                if (typeof host.getSystemInfoSync === 'function') info = host.getSystemInfoSync();
            } catch (error) {
                return 0;
            }
        }
        if (!info || !(info.screenWidth > 0 && info.screenHeight > 0)) return 0;

        var width = info.screenWidth;
        var height = info.screenHeight;
        var area = info.safeArea;
        var hasArea = area && area.right > area.left && area.bottom > area.top;
        var left = hasArea ? area.left : 0;
        var right = hasArea ? area.right : width;
        var top = hasArea ? area.top : 0;
        var bottom = hasArea ? area.bottom : height;
        if (info.statusBarHeight > top && info.statusBarHeight < bottom)
            top = info.statusBarHeight;

        try {
            if (typeof host.getMenuButtonBoundingClientRect === 'function') {
                var menu = host.getMenuButtonBoundingClientRect();
                if (menu && menu.right > menu.left && menu.bottom > menu.top && menu.bottom < bottom)
                    top = Math.max(top, menu.bottom);
            }
        } catch (error) {
            // 拿不到胶囊位置时，状态栏安全区依然可用。
        }

        var xMin = Math.max(0, left / width);
        var xMax = Math.min(1, right / width);
        var yMin = Math.max(0, 1 - bottom / height);
        var yMax = Math.min(1, 1 - top / height);
        if (!(xMax > xMin && yMax > yMin)) return 0;

        HEAPF32[leftPtr >>> 2] = xMin;
        HEAPF32[bottomPtr >>> 2] = yMin;
        HEAPF32[rightPtr >>> 2] = xMax;
        HEAPF32[topPtr >>> 2] = yMax;
        return 1;
    },

    // 供 MiniGameDebugOverlay（运行时遮挡区叠加层）使用：返回**真实**胶囊按钮矩形和状态栏高度。
    // 输出都是 0~1 归一化值，原点左下（Unity 习惯），C# 侧再换算成像素铺色块。
    CommonUI_GetMenuButtonRect: function (xMinPtr, yMinPtr, xMaxPtr, yMaxPtr, statusBarPtr) {
        var host = typeof tt !== 'undefined' ? tt : (typeof wx !== 'undefined' ? wx : null);
        if (!host) return 0;
        if (typeof host.getMenuButtonBoundingClientRect !== 'function') return 0;

        var menu;
        try {
            menu = host.getMenuButtonBoundingClientRect();
        } catch (error) {
            return 0;
        }
        if (!menu || !(menu.width > 0 && menu.height > 0)) return 0;

        var info;
        try {
            if (typeof host.getWindowInfo === 'function') info = host.getWindowInfo();
        } catch (error) {}
        if (!info || !(info.screenWidth > 0 && info.screenHeight > 0)) {
            try {
                if (typeof host.getSystemInfoSync === 'function') info = host.getSystemInfoSync();
            } catch (error) {
                return 0;
            }
        }
        if (!info || !(info.screenWidth > 0 && info.screenHeight > 0)) return 0;

        var width = info.screenWidth;
        var height = info.screenHeight;

        HEAPF32[xMinPtr >>> 2] = Math.max(0, menu.left / width);
        HEAPF32[yMinPtr >>> 2] = Math.max(0, 1 - menu.bottom / height);
        HEAPF32[xMaxPtr >>> 2] = Math.min(1, menu.right / width);
        HEAPF32[yMaxPtr >>> 2] = Math.min(1, 1 - menu.top / height);
        HEAPF32[statusBarPtr >>> 2] = (info.statusBarHeight > 0 ? info.statusBarHeight : 0) / height;
        return 1;
    }
});
