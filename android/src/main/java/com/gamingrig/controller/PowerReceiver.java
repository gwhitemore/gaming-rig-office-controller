package com.gamingrig.controller;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.os.PowerManager;

public class PowerReceiver extends BroadcastReceiver {
    private static final String TAG = "PowerReceiver";

    @Override
    public void onReceive(Context context, Intent intent) {
        String action = intent != null ? intent.getAction() : null;
        if (Intent.ACTION_POWER_CONNECTED.equals(action)) {
            // PC started up / USB power applied -> Wake up screen and bring HUD to front
            try {
                PowerManager pm = (PowerManager) context.getSystemService(Context.POWER_SERVICE);
                if (pm != null) {
                    PowerManager.WakeLock wakeLock = pm.newWakeLock(
                            PowerManager.SCREEN_BRIGHT_WAKE_LOCK |
                            PowerManager.ACQUIRE_CAUSES_WAKEUP |
                            PowerManager.ON_AFTER_RELEASE,
                            "GamingRig:PowerWakeLock"
                    );
                    wakeLock.acquire(5000);
                }
            } catch (Exception ignored) {
            }

            try {
                Intent launchIntent = new Intent(context, MainActivity.class);
                launchIntent.setAction("com.gamingrig.controller.POWER_CONNECTED");
                launchIntent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK |
                                      Intent.FLAG_ACTIVITY_SINGLE_TOP |
                                      Intent.FLAG_ACTIVITY_REORDER_TO_FRONT);
                context.startActivity(launchIntent);
            } catch (Exception ignored) {
            }
        } else if (Intent.ACTION_POWER_DISCONNECTED.equals(action)) {
            // PC shut down / USB power disconnected -> Notify MainActivity to sleep screen
            try {
                Intent sleepIntent = new Intent(context, MainActivity.class);
                sleepIntent.setAction("com.gamingrig.controller.POWER_DISCONNECTED");
                sleepIntent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK |
                                      Intent.FLAG_ACTIVITY_SINGLE_TOP);
                context.startActivity(sleepIntent);
            } catch (Exception ignored) {
            }
        }
    }
}
