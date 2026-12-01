mergeInto(LibraryManager.library, {
    AdeWechatShare: function (receiverPtr, requestId, imageUrlIdPtr) {
        var receiver = UTF8ToString(receiverPtr);
        var imageUrlId = UTF8ToString(imageUrlIdPtr);
        var settled = false;
        var finish = function (success, message) {
            if (settled) return;
            settled = true;
            SendMessage(receiver, "OnWechatShareCompleted", JSON.stringify({
                requestId: requestId,
                success: success,
                message: message || ""
            }));
        };
        try {
            if (typeof wx === "undefined" || typeof wx.shareAppMessage !== "function") {
                finish(false, "当前环境不支持微信分享。");
                return;
            }
            wx.shareAppMessage({
                imageUrlId: imageUrlId,
                success: function () { finish(true, ""); },
                fail: function (result) {
                    finish(false, result && result.errMsg ? result.errMsg : "分享失败或已取消");
                }
            });
            // 不将 API 返回、complete 或 OnShow 当作成功。
            // 未提供成功回调的微信运行环境由 C# 超时恢复按钮，不发奖励。
        } catch (error) {
            finish(false, error && error.message ? error.message : "微信分享调用失败");
        }
    }
});
