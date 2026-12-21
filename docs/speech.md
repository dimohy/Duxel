# Local speech recognition

[한국어](https://github.com/dimohy/Duxel/blob/main/docs/speech.ko.md)

**Powered by Moonshine AI**

Reference `Duxel.Speech` at the same version as your Duxel host. The .NET 8–11 API accepts mono signed 16-bit PCM at 16 kHz, from 250 ms to 8 seconds per utterance. The application owns the microphone, silence detection, model lifetime and delivery of the resulting text. No model weights or recording service are included in the package.

```csharp
using Duxel.Speech;

static async Task<string> ListenAsync(short[] pcm, Uri model, string cache, CancellationToken cancel)
{
    await using var speech = await MoonshineTiny.OpenAsync(
        SpeechLanguage.English, model, cache, cancel);
    var result = await speech.RecognizeAsync(pcm, cancel);
    return result.IsUsable() ? result.Text : string.Empty;
}
```

Use `SpeechLanguage.Korean` with the Korean pack. Choose one language at a time. Mixed languages and names can be difficult to recognize. Let people review a draft before posting it.

## Check the sound and the draft

`RecognizeAsync` subtracts the mean from each 40 ms window before checking for a periodic vowel sound and changes in level and timbre. If the signal shows little evidence of speech, as can happen with a ringing clap or typing, it returns empty text without running the model.

After decoding, the recognizer checks the mean score and the proportion of weak tokens. Brief replies need a stronger score when pitch is unclear. For an uncertain short reply, a single word over a long sound or a repeated word, it may add 65 ms of leading silence and decode again. Letters and digits must agree, ignoring case, spacing and punctuation. If a short utterance ends abruptly and scores just below the cutoff, the recognizer can instead retry once with trailing silence.

If a Korean draft resembles a recitation of consonants with the same vowel, such as “가나다라마바사”, the decoder scores each successive syllable against ending the sequence. To check an uncertain syllable, it can preserve spaces from the first pass, trim leading silence or slow the recording slightly. Without enough evidence it keeps the original draft. These checks take extra inference time and use the same model.

`IsUsable()` requires a complete, readable result with sufficient confidence. `MeanLogProbability` is the mean log probability under the selected decoding grammar. It does not predict word accuracy. Quiet speech can be missed and a cough or a nearby conversation may still produce text. Apply `SpeechLexicon.Correct` only to accepted speech to match whole words, explicit aliases and unambiguous Korean pronunciations.

## Prepare and host the models

Review the terms below. From the Duxel checkout, run Python 3 with NumPy. Provide separate paths for the downloaded originals and the web files. Add `--language en` or `--language ko` to prepare only one pack.

```powershell
python scripts/Prepare-Speech.py --origin $modelCache --output "$site/speech/v1"
```

The script checks each upstream file against a pinned SHA-256 digest. Serve each language folder with `tiny.dat`, `Notice.txt` and `LICENSE.txt`. Preserve the versioned paths and cache the model files on disk. The client verifies the exact bytes before use. A modified model requires an updated version and digest.

- On desktop pass a local file URI or an HTTPS URL such as `https://example.org/speech/v1/en/tiny.dat`. HTTP is accepted for loopback tests. The optional cache stores only verified models. The GPU keeps its own matrices after the read-only file mapping closes.
- On the web, publish the standard Duxel browser host and serve the pack from the same origin. Use a relative URI such as `new Uri("speech/v1/en/tiny.dat", UriKind.Relative)`. Serve `duxel/speech/` as JavaScript modules and WebAssembly over HTTPS or localhost. A dedicated worker selects WebGPU when available and falls back to local WebAssembly SIMD. Use the hosted app for recognition. A standalone offline preview cannot download models.

Open only the selected language when the user starts dictation. Web players reuse verified files from Cache Storage and recheck their hashes before each load. Clearing site data removes the cache. If storage is unavailable the browser can fetch the model again. No audio or text is stored there. Closing the worker releases the active model.
- Keep one recognizer for a short conversation, then await `DisposeAsync`. Release it when switching language, muting or leaving the app. Check `Backend` and `DeviceName` for the active compute path. The Vulkan queue is separate from the rendering queue.

## Model terms

The [English checkpoint](https://huggingface.co/moonshine-ai/moonshine-tiny) uses the MIT license. The [Korean checkpoint](https://huggingface.co/moonshine-ai/moonshine-tiny-ko/blob/main/LICENSE.txt) has its own Moonshine AI Community License. Review its distribution and attribution requirements, [registration for commercial use](https://www.moonshine.ai/community-license) and the annual revenue limit including affiliates. Seek a commercial license before exceeding the limit. Distribute the generated license and notice files and display the attribution shown above prominently in your product or documentation.

## Rebuild and test

The package ships compiled kernels. To regenerate them, use `scripts/Build-SpeechKernels.ps1` with Slang and spirv-val from the Vulkan SDK and the clang++ from the browser toolchain. Use `-Clang` for a custom path. Both GPU targets use `Kernels/moonshine.slang`. The browser CPU worker uses `Kernels/cpu.cpp`.

Run `tests/Duxel.Speech.Tests` with `lexicon` for correction checks or `profile ko <tiny.dat> <clip.f32>` for the local recognizer. To compare hardware, pass `ko <tiny.dat> <plans> <clip.f32> ...`, then run `node tests/Duxel.Speech.Tests/Test-Speech.cjs <speech/v1> <clip-folder> <plans> webgpu ko <clip-stem> ...` with Playwright Core and Edge. Repeat with `wasm` and the English pack. Use public or synthesized little-endian, mono 16 kHz float32 clips. The plan files contain recognized token IDs.
