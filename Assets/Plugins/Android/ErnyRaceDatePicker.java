package com.blingar;

import android.app.Activity;
import android.app.DatePickerDialog;
import android.content.DialogInterface;
import android.util.Log;
import com.blingar.racedatepicker.R;
import com.unity3d.player.UnityPlayer;
import java.util.GregorianCalendar;

public final class ErnyRaceDatePicker {
    public static void open(Activity activity, String receiver, int request, boolean from,
                            int initial, int min, int max) {
        if (activity == null) {
            send(receiver, request, "unavailable");
            return;
        }
        activity.runOnUiThread(() -> {
            if (activity.isFinishing() || activity.isDestroyed()) {
                send(receiver, request, "unavailable");
                return;
            }
            try {
                String[] result = { "cancel" };
                DatePickerDialog dialog = new DatePickerDialog(activity, R.style.ErnyRaceDatePicker,
                    (view, year, month, day) -> result[0] = Integer.toString(year * 10000 + (month + 1) * 100 + day),
                    initial / 10000, initial / 100 % 100 - 1, initial % 100);
                dialog.setTitle(from ? "From date" : "To date");
                dialog.getDatePicker().setMinDate(localMillis(min));
                dialog.getDatePicker().setMaxDate(localMillis(max));
                dialog.setButton(DialogInterface.BUTTON_NEUTRAL, "Clear", (ignored, button) -> result[0] = "clear");
                dialog.setOnDismissListener(ignored -> send(receiver, request, result[0]));
                dialog.show();
            } catch (RuntimeException ex) {
                Log.w("ErnyRaceDatePicker", "Couldn't show date picker", ex);
                send(receiver, request, "unavailable");
            }
        });
    }

    private static long localMillis(int date) {
        return new GregorianCalendar(date / 10000, date / 100 % 100 - 1, date % 100).getTimeInMillis();
    }

    private static void send(String receiver, int request, String result) {
        UnityPlayer.UnitySendMessage(receiver, "OnNativeRaceDatePicked", request + ":" + result);
    }
}
