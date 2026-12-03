package com.gamingrig.controller;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.DialogInterface;
import android.content.Intent;
import android.content.SharedPreferences;
import android.graphics.Color;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.PowerManager;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.view.View;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;
import android.webkit.JavascriptInterface;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.EditText;
import android.widget.FrameLayout;

public class MainActivity extends Activity {
    private static final String PREFS_NAME = "CockpitPrefs";
    private static final String KEY_SERVER_HOST = "server_host";
    private static final String DEFAULT_HOST = "127.0.0.1:17500";

    private WebView mWebView;
    private SharedPreferences mPrefs;
    private String mCurrentHost;
    private boolean mIsErrorState = false;
    private Handler mHandler;
    private Runnable mStandbySleepRunnable;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);

        mHandler = new Handler(Looper.getMainLooper());
        mPrefs = getSharedPreferences(PREFS_NAME, MODE_PRIVATE);
        mCurrentHost = mPrefs.getString(KEY_SERVER_HOST, DEFAULT_HOST);

        // Keep screen on based on user preference (default: true)
        boolean keepAwake = mPrefs.getBoolean("screen_awake", true);
        if (keepAwake) {
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        } else {
            getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        }

        // Show when locked & turn screen on for auto-wake on PC startup
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O_MR1) {
            setShowWhenLocked(true);
            setTurnScreenOn(true);
        } else {
            getWindow().addFlags(
                WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED |
                WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON |
                WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD
            );
        }

        FrameLayout root = new FrameLayout(this);
        root.setBackgroundColor(Color.BLACK);

        mWebView = new WebView(this);
        mWebView.setBackgroundColor(Color.BLACK);
        configureWebView(mWebView);

        root.addView(mWebView, new FrameLayout.LayoutParams(
            FrameLayout.LayoutParams.MATCH_PARENT,
            FrameLayout.LayoutParams.MATCH_PARENT
        ));

        // Long click on header/screen to edit host
        root.setOnLongClickListener(new View.OnLongClickListener() {
            @Override
            public boolean onLongClick(View v) {
                showHostSettingsDialog();
                return true;
            }
        });

        setContentView(root);

        root.post(new Runnable() {
            @Override
            public void run() {
                applyImmersiveFullscreen();
            }
        });

        loadControllerUrl();
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        handlePowerIntent(intent);
    }

    private void handlePowerIntent(Intent intent) {
        if (intent == null) return;
        String action = intent.getAction();
        if ("com.gamingrig.controller.POWER_DISCONNECTED".equals(action)) {
            // PC shut down / power lost -> enter standby sleep
            enterStandbySleep();
        } else if ("com.gamingrig.controller.POWER_CONNECTED".equals(action)) {
            // PC powered up -> wake up and reconnect
            exitStandbyWake();
            loadControllerUrl();
        }
    }

    private void configureWebView(WebView webView) {
        WebSettings s = webView.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setDatabaseEnabled(true);
        s.setAllowFileAccess(true);
        s.setCacheMode(WebSettings.LOAD_NO_CACHE);
        s.setMediaPlaybackRequiresUserGesture(false);

        webView.addJavascriptInterface(new WebAppInterface(this), "AndroidApp");

        webView.setWebViewClient(new WebViewClient() {
            @Override
            public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
                super.onReceivedError(view, request, error);
                if (request != null && request.isForMainFrame()) {
                    showOfflineRecoveryPage();
                }
            }

            @Override
            public void onPageFinished(WebView view, String url) {
                super.onPageFinished(view, url);
                if (url != null && !url.startsWith("data:")) {
                    mIsErrorState = false;
                    cancelStandbySleep();
                    exitStandbyWake();
                }
            }
        });
    }

    private void loadControllerUrl() {
        mIsErrorState = false;
        cancelStandbySleep();
        String target = "http://" + mCurrentHost;
        mWebView.loadUrl(target);
    }

    private void showOfflineRecoveryPage() {
        mIsErrorState = true;

        // Schedule standby sleep after 15 seconds if PC remains offline/shut down
        scheduleStandbySleep(15000);

        String html = "<!DOCTYPE html><html><head><meta charset='utf-8'>"
            + "<meta name='viewport' content='width=device-width, initial-scale=1.0'>"
            + "<style>"
            + "body{background:#000;color:#fff;font-family:sans-serif;display:flex;flex-direction:column;align-items:center;justify-content:center;height:100vh;margin:0;text-align:center;}"
            + "h1{color:#00f0ff;font-size:1.6rem;margin-bottom:8px;}"
            + "p{color:#8b949e;margin-bottom:20px;font-size:0.95rem;}"
            + ".btn{background:#161f2e;color:#00f0ff;border:2px solid #00f0ff;padding:12px 24px;border-radius:8px;font-size:1rem;font-weight:bold;cursor:pointer;margin:6px;}"
            + ".btn-sub{border-color:#303d52;color:#8b949e;}"
            + ".standby-pill{background:#1a1005;color:#ff9800;border:1px solid #ff9800;padding:6px 14px;border-radius:20px;font-size:0.8rem;font-weight:bold;margin-bottom:14px;}"
            + "</style>"
            + "<script>"
            + "setInterval(function(){ window.location.href = 'http://" + mCurrentHost + "'; }, 3000);"
            + "</script></head><body>"
            + "<div class='standby-pill'>💤 PC STANDBY / OFF</div>"
            + "<h1>RIG CONTROLLER STANDBY</h1>"
            + "<p>Target: <b>http://" + mCurrentHost + "</b><br>Screen will dim. Auto-wakes when PC starts...</p>"
            + "<div>"
            + "<button class='btn' onclick=\"window.location.href='http://" + mCurrentHost + "'\">Retry Now</button>"
            + "<button class='btn btn-sub' onclick=\"AndroidApp.openSettings()\">Change IP / Port</button>"
            + "</div></body></html>";

        mWebView.loadDataWithBaseURL("http://" + mCurrentHost, html, "text/html", "UTF-8", null);
    }

    private void scheduleStandbySleep(long delayMs) {
        cancelStandbySleep();
        mStandbySleepRunnable = new Runnable() {
            @Override
            public void run() {
                if (mIsErrorState) {
                    enterStandbySleep();
                }
            }
        };
        mHandler.postDelayed(mStandbySleepRunnable, delayMs);
    }

    private void cancelStandbySleep() {
        if (mStandbySleepRunnable != null) {
            mHandler.removeCallbacks(mStandbySleepRunnable);
            mStandbySleepRunnable = null;
        }
    }

    private void enterStandbySleep() {
        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    // Release screen awake flag so display can turn off
                    getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);

                    // Dim screen brightness to lowest setting
                    WindowManager.LayoutParams lp = getWindow().getAttributes();
                    lp.screenBrightness = 0.01f;
                    getWindow().setAttributes(lp);
                } catch (Exception ignored) {
                }
            }
        });
    }

    private void exitStandbyWake() {
        runOnUiThread(new Runnable() {
            @Override
            public void run() {
                try {
                    // Restore screen brightness to default
                    WindowManager.LayoutParams lp = getWindow().getAttributes();
                    lp.screenBrightness = WindowManager.LayoutParams.BRIGHTNESS_OVERRIDE_NONE;
                    getWindow().setAttributes(lp);

                    // Re-acquire bright screen lock
                    getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);

                    PowerManager pm = (PowerManager) getSystemService(Context.POWER_SERVICE);
                    if (pm != null) {
                        PowerManager.WakeLock wl = pm.newWakeLock(
                            PowerManager.SCREEN_BRIGHT_WAKE_LOCK |
                            PowerManager.ACQUIRE_CAUSES_WAKEUP |
                            PowerManager.ON_AFTER_RELEASE,
                            "GamingRig:AutoWake"
                        );
                        wl.acquire(4000);
                    }
                } catch (Exception ignored) {
                }
            }
        });
    }

    public void showHostSettingsDialog() {
        AlertDialog.Builder builder = new AlertDialog.Builder(this);
        builder.setTitle("Controller Host & Port");

        final EditText input = new EditText(this);
        input.setText(mCurrentHost);
        input.setSelection(mCurrentHost.length());
        builder.setView(input);

        builder.setPositiveButton("Save & Connect", new DialogInterface.OnClickListener() {
            @Override
            public void onClick(DialogInterface dialog, int which) {
                String val = input.getText().toString().trim();
                if (!val.isEmpty()) {
                    val = val.replace("http://", "").replace("https://", "");
                    if (val.endsWith("/")) val = val.substring(0, val.length() - 1);
                    mCurrentHost = val;
                    mPrefs.edit().putString(KEY_SERVER_HOST, mCurrentHost).apply();
                    loadControllerUrl();
                }
            }
        });

        builder.setNeutralButton("Use USB (localhost)", new DialogInterface.OnClickListener() {
            @Override
            public void onClick(DialogInterface dialog, int which) {
                mCurrentHost = "127.0.0.1:17500";
                mPrefs.edit().putString(KEY_SERVER_HOST, mCurrentHost).apply();
                loadControllerUrl();
            }
        });

        builder.setNegativeButton("Cancel", null);
        builder.show();
    }

    @Override
    protected void onResume() {
        super.onResume();
        applyImmersiveFullscreen();
        if (mPrefs != null) {
            boolean keepAwake = mPrefs.getBoolean("screen_awake", true);
            if (keepAwake && !mIsErrorState) {
                getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
            }
        }
        if (mIsErrorState) {
            loadControllerUrl();
        }
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) {
            applyImmersiveFullscreen();
        }
    }

    @Override
    public void onConfigurationChanged(android.content.res.Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        applyImmersiveFullscreen();
    }

    private void applyImmersiveFullscreen() {
        try {
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                View decor = getWindow().peekDecorView();
                if (decor != null) {
                    WindowInsetsController controller = decor.getWindowInsetsController();
                    if (controller != null) {
                        controller.hide(WindowInsets.Type.statusBars() | WindowInsets.Type.navigationBars());
                        controller.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
                        return;
                    }
                }
            }
            View decor = getWindow().peekDecorView();
            if (decor == null) {
                decor = getWindow().getDecorView();
            }
            if (decor != null) {
                decor.setSystemUiVisibility(
                    View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY |
                    View.SYSTEM_UI_FLAG_LAYOUT_STABLE |
                    View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION |
                    View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN |
                    View.SYSTEM_UI_FLAG_HIDE_NAVIGATION |
                    View.SYSTEM_UI_FLAG_FULLSCREEN
                );
            }
        } catch (Exception ignored) {
        }
    }

    public class WebAppInterface {
        Context mContext;

        WebAppInterface(Context c) {
            mContext = c;
        }

        @JavascriptInterface
        public void vibrate(int ms) {
            try {
                Vibrator v = (Vibrator) mContext.getSystemService(Context.VIBRATOR_SERVICE);
                if (v != null) {
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
                        v.vibrate(VibrationEffect.createOneShot(ms > 0 ? ms : 15, VibrationEffect.DEFAULT_AMPLITUDE));
                    } else {
                        v.vibrate(ms > 0 ? ms : 15);
                    }
                }
            } catch (Exception ignored) {
            }
        }

        @JavascriptInterface
        public void openSettings() {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    showHostSettingsDialog();
                }
            });
        }

        @JavascriptInterface
        public void setScreenAwake(final boolean keepOn) {
            runOnUiThread(new Runnable() {
                @Override
                public void run() {
                    if (keepOn) {
                        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
                    } else {
                        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
                    }
                    if (mPrefs != null) {
                        mPrefs.edit().putBoolean("screen_awake", keepOn).apply();
                    }
                }
            });
        }

        @JavascriptInterface
        public boolean isScreenAwake() {
            return mPrefs != null && mPrefs.getBoolean("screen_awake", true);
        }

        @JavascriptInterface
        public void sleepScreen() {
            enterStandbySleep();
        }

        @JavascriptInterface
        public void wakeScreen() {
            exitStandbyWake();
        }
    }
}
