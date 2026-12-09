package com.blingar;

import android.app.Activity;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Path;
import android.graphics.Rect;
import android.graphics.Region;
import android.os.SystemClock;
import android.view.MotionEvent;
import android.view.View;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceError;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.FrameLayout;

public final class ErnyRaceWebView {
    private static RaceBrowser browser;
    private static FrameLayout container;
    private static RaceFrame frame;
    private static volatile String currentAddress, landingAddress;
    private static volatile float cookieInset;
    private static volatile boolean loadFailed;
    private static boolean showRequested;

    public static boolean hasLoadError() { return loadFailed; }
    public static float cookieBannerInset() { return cookieInset; }

    public static void measureCookieBanner(Activity activity, String script) {
        activity.runOnUiThread(() -> {
            RaceBrowser view = browser;
            // Reading DOM geometry can trigger layout. Keep that work off the scroll path.
            if (view == null || loadFailed || view.measuringCookie
                || SystemClock.uptimeMillis() - view.lastScrollMs < 180L) return;
            view.measuringCookie = true;
            view.evaluateJavascript(script, value -> {
                view.measuringCookie = false;
                if (view != browser || loadFailed) return;
                try { cookieInset = Float.parseFloat(value); }
                catch (NumberFormatException | NullPointerException ignored) { cookieInset = 0; }
            });
        });
    }

    public static String address(boolean landing) {
        return landing ? landingAddress : currentAddress;
    }

    public static void open(Activity activity, String url) {
        activity.runOnUiThread(() -> {
            closeView();
            currentAddress = url;
            landingAddress = null;
            container = activity.findViewById(android.R.id.content);
            frame = new RaceFrame(activity);
            frame.setVisibility(View.INVISIBLE);
            showRequested = true;
            browser = new RaceBrowser(activity);
            browser.setBackgroundColor(Color.WHITE);
            WebSettings settings = browser.getSettings();
            settings.setJavaScriptEnabled(true);
            settings.setDomStorageEnabled(true);
            settings.setAllowFileAccess(false);
            settings.setAllowContentAccess(false);
            settings.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
            browser.setWebViewClient(new WebViewClient() {
                @Override
                public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                    return !"https".equalsIgnoreCase(request.getUrl().getScheme());
                }

                @Override
                public void doUpdateVisitedHistory(WebView view, String url, boolean reload) {
                    if (view == browser) currentAddress = url;
                }

                @Override
                public void onPageFinished(WebView view, String url) {
                    if (view == browser && !loadFailed && landingAddress == null) landingAddress = view.getUrl();
                }

                @Override
                public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
                    if (request.isForMainFrame()) showLoadError(view);
                }

                @Override
                public void onReceivedHttpError(WebView view, WebResourceRequest request, WebResourceResponse response) {
                    if (request.isForMainFrame()) showLoadError(view);
                }
            });
            frame.addView(browser, new FrameLayout.LayoutParams(-1, -1));
            container.addView(frame, new FrameLayout.LayoutParams(0, 0));
            browser.loadUrl(url);
        });
    }

    public static void layout(Activity activity, float left, float top, float right, float bottom,
                              float cutLeft, float cutTop, float cutRight, float cutBottom) {
        activity.runOnUiThread(() -> {
            if (frame == null) return;
            int w = container.getWidth(), h = container.getHeight();
            int x = Math.round(left * w), y = Math.round(top * h);
            int width = Math.max(0, Math.round(right * w) - x);
            int height = Math.max(0, Math.round(bottom * h) - y);
            FrameLayout.LayoutParams bounds = (FrameLayout.LayoutParams)frame.getLayoutParams();
            if (bounds.width != width || bounds.height != height
                || bounds.leftMargin != x || bounds.topMargin != y) {
                bounds.width = width;
                bounds.height = height;
                bounds.leftMargin = x;
                bounds.topMargin = y;
                frame.setLayoutParams(bounds);
            }
            frame.setCutout((int)Math.floor(cutLeft * w) - x, (int)Math.floor(cutTop * h) - y,
                (int)Math.ceil(cutRight * w) - x, (int)Math.ceil(cutBottom * h) - y);
            updateVisibility();
        });
    }

    public static void visible(Activity activity, boolean visible) {
        activity.runOnUiThread(() -> {
            showRequested = visible;
            updateVisibility();
        });
    }

    public static void close(Activity activity) {
        activity.runOnUiThread(ErnyRaceWebView::closeView);
    }

    private static void showLoadError(WebView view) {
        if (view != browser) return;
        loadFailed = true;
        cookieInset = 0;
        updateVisibility();
    }

    private static void updateVisibility() {
        if (frame != null) frame.setVisibility(showRequested && !loadFailed ? View.VISIBLE : View.INVISIBLE);
    }

    private static void closeView() {
        loadFailed = false;
        cookieInset = 0;
        if (browser == null) return;
        container.removeView(frame);
        frame.removeView(browser);
        browser.stopLoading();
        browser.destroy();
        browser = null;
        frame = null;
        container = null;
    }

    private static final class RaceBrowser extends WebView {
        boolean measuringCookie;
        long lastScrollMs;

        RaceBrowser(Activity activity) { super(activity); }

        @Override
        protected void onScrollChanged(int x, int y, int oldX, int oldY) {
            lastScrollMs = SystemClock.uptimeMillis();
            super.onScrollChanged(x, y, oldX, oldY);
        }
    }

    // The cutout stays in the parent's coordinates while the page moves underneath it.
    private static final class RaceFrame extends FrameLayout {
        final Path cutout = new Path();
        final Rect cutoutBounds = new Rect();
        final Region cutoutHit = new Region(), clipBounds = new Region();

        RaceFrame(Activity activity) { super(activity); }

        void setCutout(int left, int top, int right, int bottom) {
            if (cutoutBounds.left == left && cutoutBounds.top == top
                && cutoutBounds.right == right && cutoutBounds.bottom == bottom) return;
            cutoutBounds.set(left, top, right, bottom);
            cutout.reset();
            if (!cutoutBounds.isEmpty()) {
                float radius = Math.min(right - left, bottom - top) * .5f;
                cutout.addRoundRect(left, top, right, bottom, radius, radius, Path.Direction.CW);
            }
            clipBounds.set(cutoutBounds);
            cutoutHit.setPath(cutout, clipBounds);
            invalidate();
        }

        @Override
        @SuppressWarnings("deprecation")
        protected void dispatchDraw(Canvas canvas) {
            if (cutout.isEmpty()) {
                super.dispatchDraw(canvas);
                return;
            }
            int saved = canvas.save();
            if (android.os.Build.VERSION.SDK_INT >= 26) canvas.clipOutPath(cutout);
            else canvas.clipPath(cutout, Region.Op.DIFFERENCE);
            super.dispatchDraw(canvas);
            canvas.restoreToCount(saved);
        }

        @Override
        public boolean dispatchTouchEvent(MotionEvent event) {
            if (event.getActionMasked() == MotionEvent.ACTION_DOWN
                && cutoutHit.contains((int)event.getX(), (int)event.getY())) return false;
            return super.dispatchTouchEvent(event);
        }
    }
}
