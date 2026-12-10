# N Zone — Build នៅលើ Cloud (GitHub / Unity Build Automation)

## ការពិតសំខាន់ (2026-12-10)
GitHub Actions ម៉ាស៊ីនរបស់ GitHub (hosted runners) **ធ្វើមិនបាន** សម្រាប់ Unity Personal license
ថ្មី — Unity បានបិទការ activate license offline សម្រាប់ Personal ហើយ (ដូចបញ្ហា .alf/.ulf ដែលយើងជួប)។
GameCI (game-ci/unity-builder) ក៏ត្រូវការ license ដែល activate offline បានដែរ, ដូច្នេះវាក៏ជាប់ដែរ។
កុំសាកវិធី page-editing ឬ tool ដែលគេថាឆ្លងកាត់វិធីនេះ — វាអាចធ្វើឲ្យគណនី Unity មានហានិភ័យ។

## វិធីដែលធ្វើបាន

### វិធីទី 1 — Unity Build Automation (ណែនាំ)
Unity ខ្លួនឯង build ឲ្យនៅលើម៉ាស៊ីនរបស់គេ, free tier (2026: 100 នាទី Linux / ខែ)។
1. បង្កើត repo នៅ GitHub ហើយ push គម្រោងនេះទៅ (ប្រើ `.gitignore` ក្នុង project នេះ — កុំ push
   `Library/`, `Temp/`, `Logs/`, `obj/`, `Build/` ទៅ)។
2. ចូល https://dashboard.unity3d.com → DevOps → Build Automation → New Project/Build Target។
3. Connect GitHub repo, ជ្រើស branch `main`, Target: Android, Unity version: 2022.3.62f1។
4. Run Build → Download APK ពេលរួច។
   - Play Store ត្រូវការ AAB (Android App Bundle), មិនមែន APK ទេ — ជ្រើស Build Target ជា AAB ពេល
     build សម្រាប់ Play Store។ APK សម្រាប់ដំឡើងសាកលើទូរស័ព្ទផ្ទាល់បាន។

### វិធីទី 2 — Self-hosted runner (ម៉ាស៊ីនដែល login Unity រួចហើយ)
GitHub Actions គ្រាន់តែបញ្ជា, តែ build ធ្វើនៅលើម៉ាស៊ីនដែលបាន sign in Unity រួច (ឧ. កុំព្យូទ័រផ្ទាល់ខ្លួន
របស់ Lyly, ឬ VM នេះដែល license activate រួចហើយ)។ ម៉ាស៊ីននេះ RAM តិច, ដូច្នេះយឺត។

### វិធីទី 3 — Unity Pro/Plus + GameCI
បើមាន Unity Pro/Plus (serial), GameCI នៅលើ hosted runners ធ្វើបានធម្មតា។ មិនមែន free ទេ។

## ស្ថានភាពបច្ចុប្បន្ន
- License Personal activate រួចហើយនៅលើ VM នេះ (2026-12-10) — build ក្នុងស្រុកកំពុងជួសជុល។
- គម្រោងនេះ: Unity 2022.3.62f1, package `com.lyly.nzone`, Android min API 24 / target API 34,
  build script: `Assets/Editor/BuildScript.cs` → `BuildScript.BuildAndroid`។
