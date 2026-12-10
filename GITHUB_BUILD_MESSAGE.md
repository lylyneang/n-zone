# សារសម្រាប់ AI មួយទៀត — Build N Zone លើ GitHub

Project: N Zone — Unity **2022.3.62f1**, package `com.lyly.nzone`, scene `Assets/Scenes/Phnom.unity`
គោលដៅ: build APK Android នៅលើម៉ាស៊ីន GitHub (លឿន ~10 នាទី) មិនប្រើកុំព្យូទ័រយើង។

## ⚠️ ចំណុចសំខាន់បំផុតមុនគេ: UNITY_LICENSE (.ulf) ប្រើមិនបានជាមួយ Personal license

ថ្ងៃនេះបានសាកផ្ទាល់នៅ license.unity3d.com ហើយ៖ upload file `.alf` បានជោគជ័យ
តែ Unity ប្រាប់ថា **"You are not eligible to activate your license offline.
Offline activation is available only for Enterprise and Industry seats."**
គណនីនេះជា Unity Personal (free) ដូច្នេះយក `.ulf` តាមវិធី `.alf` មិនបានទេ។

ផលវិបាក៖ GameCI នៅលើ GitHub-hosted runner ត្រូវការ secret `UNITY_LICENSE`
(.ulf) ដើម្បី activate — វានឹងជាប់នៅជំហាន activate license ដែរ។

**វិធីដែលដំណើរការជាមួយ Personal នៅលើ cloud គឺ Unity Build Automation**
(free tier ប្រហែល 100 នាទី Linux/month)៖
push project ទៅ GitHub រួច connect repo ក្នុង Unity Dashboard → Unity
activate license នៅលើម៉ាស៊ីន build របស់គេខ្លួនឯង មិនត្រូវការ `.ulf` ទេ។
ឬមួយទៀត៖ self-hosted runner នៅលើកុំព្យូទ័រដែលបាន sign-in Unity រួចហើយ។

បើនៅតែចង់សាក GameCI សិន ក៏បាន តែត្រូវដឹងថាទំនងជាប់ license។

## 1. ដាក់ project Unity លើ GitHub

បង្កើត repo ថ្មី រួច push project ឡើង (កុំដាក់ folder Library, Temp, Logs, Build —
ក្នុង project មាន file `.gitignore` រួចហើយ)។

## 2. បន្ថែម secret ក្នុង repo

Settings → Secrets → Actions → New secret៖

- `UNITY_EMAIL` = email Unity (`samneang030508@gmail.com`)
- `UNITY_PASSWORD` = password Unity
- `UNITY_LICENSE` = **យកមិនបានសម្រាប់ Personal** (មើលខាងលើ) — បើមាន
  Enterprise/Industry ទើបយកតាមវិធី GameCI (បង្កើត file `.alf` រួចយកទៅ
  license.unity3d.com បាន file `.ulf` មក)។

## 3. បង្កើត file `.github/workflows/build.yml`

**កែ 2 ចំណុចធៀបនឹង draft ដើម៖**

1. `unityVersion` ត្រូវតែ **2022.3.62f1** (ដូច version ក្នុង project) —
   មិនមែន 2022.3.21f1 ទេ។
2. **`buildMethod: BuildScript.BuildAndroidCI` គឺចាំបាច់** — ត្រូវដាក់។
   មូលហេតុ៖ Build Settings ក្នុង project យើងអត់មាន scene ទេ
   (`m_Scenes: []` ទទេ) ដូច្នេះ GameCI បើអត់ `buildMethod`
   នឹង build អត់បានអីទេ។ ហើយ **កុំប្រើ `BuildScript.BuildAndroid`**
   វិញ — method នោះសរសេរ output ទៅ path ក្នុងកុំព្យូទ័រយើង
   (`/home/hatch/workspace/n-zone-builds/NZone.apk`) ហើយហៅ
   `SetupAndroidPaths.Apply()` ដែល set SDK/NDK/JDK path របស់កុំព្យូទ័រយើង
   (អត់មាននៅលើ GitHub runner ទេ)។

   **មុន push ត្រូវបន្ថែម method នេះទៅក្នុង `Assets/Editor/BuildScript.cs` សិន៖**

```csharp
// CI build for GitHub Actions: same game, output to build/Android.
// IMPORTANT: does NOT call SetupAndroidPaths.Apply() — GameCI provides
// its own Android SDK/NDK on the runner.
public static void BuildAndroidCI()
{
    string[] scenes = { "Assets/Scenes/Phnom.unity" };
    string output = "build/Android/NZone.apk";

    PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.lyly.nzone");
    PlayerSettings.productName = "N Zone";
    PlayerSettings.companyName = "Lyly";
    PlayerSettings.bundleVersion = "1.0.0";
    PlayerSettings.Android.bundleVersionCode = 1;
    PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
    PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;

    PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
    PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
    PlayerSettings.allowedAutorotateToPortrait = false;
    PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
    PlayerSettings.allowedAutorotateToLandscapeLeft = true;
    PlayerSettings.allowedAutorotateToLandscapeRight = true;

    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
    EditorUserBuildSettings.buildAppBundle = false; // APK (not AAB) for direct install

    var options = new BuildPlayerOptions
    {
        scenes = scenes,
        locationPathName = output,
        target = BuildTarget.Android,
        options = BuildOptions.None
    };

    BuildReport report = BuildPipeline.BuildPlayer(options);
    if (report.summary.result != BuildResult.Succeeded)
    {
        Debug.LogError("N Zone Android build FAILED: " + report.summary.result);
        EditorApplication.Exit(1);
    }
    Debug.Log("N Zone Android build SUCCEEDED: " + output);
}
```

   File workflow `.github/workflows/build.yml` (កែរួចហើយ) មាននៅក្នុង project ស្រាប់។

```yaml
name: Build Android
on: workflow_dispatch
jobs:
  build:
    runs-on: ubuntu-latest
    steps:
      - uses: actions/checkout@v4
      - uses: game-ci/unity-builder@v4
        env:
          UNITY_LICENSE: ${{ secrets.UNITY_LICENSE }}
          UNITY_EMAIL: ${{ secrets.UNITY_EMAIL }}
          UNITY_PASSWORD: ${{ secrets.UNITY_PASSWORD }}
        with:
          targetPlatform: Android
          unityVersion: 2022.3.62f1
          buildMethod: BuildScript.BuildAndroidCI
      - uses: actions/upload-artifact@v4
        with:
          name: game-apk
          path: build/Android
```

## 4. Build

Push → ទៅ tab Actions → Run workflow → ចាំ ~10 នាទី → Download APK នៅ Artifacts។

បើជាប់ license (ទំនងខ្លាំងសម្រាប់ Personal) → ប្តូរទៅ **Unity Build
Automation** តាមវិធីខាងលើ។

---

## ចម្លើយ 4 សំណួរ — ស្ថានភាពបច្ចុប្បន្ន (2026-12-10 21:58)

1. **Repo N Zone ឈ្មោះអ្វី?**
   **`lylyneang/n-zone`** — https://github.com/lylyneang/n-zone
   (Private, ទទេ — មិនទាន់មាន file)។ Repo នេះមានរួចហើយ មិនចាំបាច់បង្កើតថ្មីទេ។

2. **Project push ឡើង GitHub រួចហើយឬនៅ?**
   **មិនទាន់ push ទេ។** Repo ទទេ។ Project នៅលើកុំព្យូទ័រយើងមាន git repo
   ក្នុងស្រុករួចហើយ (commit `89bab62`, អត់មាន Library/Temp) តែ**អត់មាន
   remote** ទេ — ត្រូវ `git remote add origin
   https://github.com/lylyneang/n-zone.git` រួច `git push`។
   ចំណាំ៖ push ពីកុំព្យូទ័រនេះត្រូវការ GitHub access token (PAT) —
   password ធម្មតា GitHub អត់អោយ push តាម git ទេ។

3. **មាន file `.github/workflows/build.yml` ហើយឬនៅ?**
   **មានហើយ** — នៅ `~/workspace/n-zone-unity/.github/workflows/build.yml`
   (commit រួចហើយក្នុង git ក្នុងស្រុក)។ កែរួចហើយ៖ `unityVersion: 2022.3.62f1`,
   `buildMethod: BuildScript.BuildAndroidCI`។ Method `BuildAndroidCI`
   បានបន្ថែមចូល `Assets/Editor/BuildScript.cs` រួចហើយ (commit `89bab62`)។

4. **ដាក់ `UNITY_EMAIL` + `UNITY_PASSWORD` ក្នុង repo secrets ហើយឬនៅ?**
   **មិនទាន់ទេ** — ត្រូវបន្ថែម secret 2 នេះក្នុង repo Settings → Secrets →
   Actions បន្ទាប់ពី push។
   (ចំណាំ៖ `UNITY_LICENSE` យកមិនបានសម្រាប់ Personal license — មើលផ្នែក
   ព្រមានខាងលើ។)
