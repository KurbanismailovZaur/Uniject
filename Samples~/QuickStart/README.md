# Quick Start

This sample is the runnable version of the package's `Documentation~/Uniject-Quick-Start.pdf`. It demonstrates a cached service, constructor injection, and an entry point.

## Run the sample

1. In Unity 6.7 or later, select **Uniject 2.0.0** in Package Manager and import **Quick Start** from **Samples**.
2. Open `QuickStart.unity` from the imported sample folder under `Assets/Samples/Uniject/2.0.0/Quick Start`.
3. Open the **Console** window and clear any previous messages.
4. Enter Play mode. The Console should display `10` once when the scene starts.

The result is shown in the Console. This minimal scene has no camera or visual interface.

## How it works

The scene contains one GameObject, **Uniject Quick Start**, with `SceneContext` and `GameInstaller`.

- `SceneContext` uses its sibling installer when the scene starts.
- `GameInstaller` registers one cached `ScoreService` and the `GameStartup` entry point.
- Uniject passes `ScoreService` into the `GameStartup` constructor.
- `GameStartup.Run()` adds 10 points and logs the resulting score.

The three scripts use the `Uniject.Samples.QuickStart` namespace and a separate assembly that references the Uniject runtime. Their behavior matches the PDF example.

## Full documentation

Unity automatically prepares constructor calls for the sample during compilation. See [Reflection Baking](https://mashabela.notion.site/1-4-Reflection-Baking-43cb35befbee81de858dc33c9c0bf062) for an example that also injects a private method.

[English](https://mashabela.notion.site/Uniject-English-327b35befbee82f4a0e68136094f1a7f) · [Русский](https://mashabela.notion.site/Uniject-68eb35befbee82a7afe801585f47ea7e)
