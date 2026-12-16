package com.lyly.nzone;

import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.provider.MediaStore;

import com.unity3d.player.UnityPlayer;
import com.unity3d.player.UnityPlayerActivity;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

// N Zone main activity: Unity player + gallery photo picker
// for the profile avatar (Neang 2026-12-16). The picked image
// is copied into the app files dir and its path is sent to
// the "AvatarPicker" GameObject (OnAvatarPicked).
public class NZoneActivity extends UnityPlayerActivity {
    private static final int PICK_AVATAR = 4711;

    public void pickAvatarImage() {
        Intent intent = new Intent(Intent.ACTION_PICK,
                MediaStore.Images.Media.EXTERNAL_CONTENT_URI);
        intent.setType("image/*");
        startActivityForResult(intent, PICK_AVATAR);
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode,
                                    Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != PICK_AVATAR) return;
        String path = "";
        if (resultCode == RESULT_OK && data != null
                && data.getData() != null) {
            try {
                Uri uri = data.getData();
                File out = new File(getFilesDir(),
                        "nzone_avatar_pick.img");
                InputStream in = getContentResolver()
                        .openInputStream(uri);
                FileOutputStream fos = new FileOutputStream(out);
                byte[] buf = new byte[8192];
                int n;
                while ((n = in.read(buf)) > 0) fos.write(buf, 0, n);
                fos.close();
                in.close();
                path = out.getAbsolutePath();
            } catch (Exception e) {
                path = "";
            }
        }
        UnityPlayer.UnitySendMessage("AvatarPicker",
                "OnAvatarPicked", path);
    }
}
