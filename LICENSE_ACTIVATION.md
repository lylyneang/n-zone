# N Zone — Unity license activation (Khmer + English)

Unity Editor 2022.3.62f1 is installed on this machine, but **no license is
activated yet**. Without a license the Editor cannot open the project or build
the APK. This is the only remaining step that needs Lyly (in a browser).

## What is ready already

- Unity Hub 4.0.3 installed (`/usr/bin/unityhub` — reinstall the .deb if the
  VM was restarted: `dpkg -i ~/workspace/unity-install/unityhub.deb`)
- Unity Editor 2022.3.62f1 at `~/Unity/Hub/Editor/2022.3.62f1`
- Android Build Support (AndroidPlayer) installed from the Mac module
- Android SDK (API 34, build-tools 34.0.0), NDK r23b, JDK 11 at `~/Android/`
- Manual activation file already created:
  `~/workspace/unity-install/activation/Unity_v2022.3.62f1.alf`

## Steps for Lyly (5 minutes, in a browser)

1. Go to https://license.unity3d.com/manual and sign in with the Unity
   account (the same account used to download Unity).
2. Upload the file `Unity_v2022.3.62f1.alf` from
   `~/workspace/unity-install/activation/`.
3. Choose **Unity Personal** (free) and download the license file
   (`.ulf`).
4. Give the `.ulf` file to Muse. Muse will activate it with:
   `Unity -batchmode -manualLicenseFile <file.ulf> -quit`
5. Then Muse can build the APK:
   `Unity -batchmode -nographics -quit -projectPath ~/workspace/n-zone-unity -executeMethod BuildScript.BuildAndroid`
   Output: `/home/hatch/workspace/n-zone-builds/NZone.apk`

## ជំហានសម្រាប់ Lyly (៥ នាទី, ក្នុង browser)

1. ចូល https://license.unity3d.com/manual ហើយ login គណនី Unity។
2. Upload file `Unity_v2022.3.62f1.alf` នៅ
   `~/workspace/unity-install/activation/`។
3. ជ្រើស **Unity Personal** (ឥតគិតថ្លៃ) ហើយ download license file (`.ulf`)។
4. ឲ្យ file `.ulf` នោះមក Muse ដើម្បី activate។
5. បន្ទាប់មក Muse អាច build APK បាន។

## Notes / កំណត់សម្គាល់

- Do NOT send your Unity password in chat. The browser sign-in above is the
  only place the password is used.
- Unity flags 2022.3.62f1 with: "Applications built with this Editor version
  have a known security issue. Update Editor before publishing." Before a
  Play Store release, consider updating to a newer 2022.3 LTS patch.
- This VM has only ~8 GB RAM. A Unity Android build may be slow or run out
  of memory; if it fails, build on a PC with more RAM instead.
