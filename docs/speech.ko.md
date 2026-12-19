# 기기에서 음성 인식하기

[English](speech.md)

**Powered by Moonshine AI**

호스트와 버전이 같은 `Duxel.Speech` 패키지를 참조하세요. .NET 8~11에서 한 번에 0.25~8초 분량의 음성을 인식합니다. 입력 형식은 16kHz, 모노, 부호 있는 16비트 PCM입니다. 앱에서 마이크를 켜고 끄고, 발화가 끝난 시점을 판단하고, 모델을 해제하고, 인식한 글을 어디에 보낼지 정합니다. 모델 가중치는 따로 받습니다.

```csharp
using Duxel.Speech;

static async Task<string> ListenAsync(short[] pcm, Uri model, string cache, CancellationToken cancel)
{
    await using var speech = await MoonshineTiny.OpenAsync(
        SpeechLanguage.Korean, model, cache, cancel);
    var result = await speech.RecognizeAsync(pcm, cancel);
    return result.Complete ? result.Text : string.Empty;
}
```

영어 음성에는 영어 모델과 `SpeechLanguage.English`를 사용하세요. 한 번에 한 언어를 선택합니다. 한영을 섞어 말하거나 배경 음악이 들릴 때, 이름을 말할 때 잘못 인식할 수 있습니다. `Complete`와 `MeanLogProbability`를 확인하고, 게시판에는 사용자가 초안을 확인한 뒤에 올리세요. `SpeechLexicon.Correct`는 사전에 등록한 단어와 별칭을 찾고, 발음 보정을 켠 한글 단어는 후보가 뚜렷할 때만 바꿉니다. 음성으로 인식한 글에만 적용하세요.

## 모델 준비와 배포

아래 이용 조건을 확인한 뒤 NumPy가 설치된 Python 3으로 다음 명령을 실행하세요. 원본을 보관할 폴더와 웹에서 제공할 폴더를 구분하세요. 한 언어만 필요하면 `--language ko` 또는 `--language en`을 덧붙이세요.

```powershell
python scripts/Prepare-Speech.py --origin $modelCache --output "$site/speech/v1"
```

원본과 변환 파일은 미리 지정한 SHA-256 해시로 확인합니다. 각 언어 폴더에 `tiny.dat`, `Notice.txt`, `LICENSE.txt`를 함께 두세요. 모델을 변경하면 경로에 쓰는 버전과 해시도 갱신해야 합니다.

- 데스크톱에서는 파일 URI 또는 `https://example.org/speech/v1/ko/tiny.dat` 같은 HTTPS 주소를 사용합니다. 로컬 테스트에서는 루프백 HTTP 주소도 쓸 수 있습니다. 캐시 폴더를 지정하면 검증한 모델을 기기에 저장합니다. GPU에 가중치를 올리고 나면 읽기 전용 파일 매핑을 해제합니다.
- 웹에서는 게임과 같은 출처에서 파일을 제공합니다. `new Uri("speech/v1/ko/tiny.dat", UriKind.Relative)`처럼 상대 경로를 넘길 수 있습니다. HTTPS나 localhost에서 `duxel/speech/` 폴더의 자바스크립트 모듈과 WebAssembly 파일을 제공하세요. 별도 작업 스레드에서 WebGPU를 우선 사용하며, GPU를 쓸 수 없을 때는 WebAssembly SIMD로 인식합니다. 단일 HTML 오프라인 미리보기에서는 모델을 내려받을 수 없으므로 웹 서버에서 확인하세요.

받아쓰기를 켤 때 선택한 언어의 모델만 불러오세요. 웹은 브라우저의 Cache Storage에 검증한 모델 파일만 저장하고 다시 열 때마다 해시를 확인합니다. 음성이나 인식한 문장은 저장하지 않습니다. 사이트 데이터를 지웠거나 저장소를 쓸 수 없으면 모델을 다시 내려받을 수 있습니다. 작업 스레드를 종료하면 실행 중인 모델을 해제합니다.
- 대화 중에는 같은 모델을 재사용하고, 대화가 끝나거나 언어를 바꿀 때, 마이크를 끄거나 앱을 닫을 때는 `DisposeAsync`로 정리하세요. `Backend`와 `DeviceName`에서 실제 연산 방식과 장치를 확인할 수 있습니다.

## 모델 이용 조건

[영어판](https://huggingface.co/moonshine-ai/moonshine-tiny)은 MIT 라이선스를 따릅니다. [한국어판](https://huggingface.co/moonshine-ai/moonshine-tiny-ko/blob/main/LICENSE.txt)은 Moonshine AI 커뮤니티 라이선스의 적용을 받습니다. 배포 및 출처 표시 의무, [상업적 이용 등록](https://www.moonshine.ai/community-license), 계열사를 포함한 연간 매출 한도를 확인하세요. 한도를 넘기기 전에 별도 라이선스를 준비하세요. 변환할 때 생성된 라이선스와 고지 파일을 함께 배포하고 제품이나 문서에 위의 출처 문구가 잘 보이도록 표시하세요.

## 다시 빌드하고 검사하기

패키지에는 컴파일한 연산 코드가 들어 있습니다. 다시 만들려면 Vulkan SDK의 Slang과 spirv-val, 웹 빌드에 사용하는 clang++를 준비하고 `scripts/Build-SpeechKernels.ps1`을 실행하세요. `-Clang`으로 경로를 지정할 수 있습니다. 두 GPU 경로는 `Kernels/moonshine.slang`을, 브라우저의 CPU 경로는 `Kernels/cpu.cpp`를 사용합니다.

`tests/Duxel.Speech.Tests`에 `lexicon`을 넘기면 사전을, `profile ko <tiny.dat> <clip.f32>`를 넘기면 인식과 자원 사용량을 확인합니다. 세 연산 방식의 결과를 비교하는 명령은 [영문 안내](speech.md#rebuild-and-test)에 있습니다. 검사에는 16kHz 모노 32비트 부동소수점 형식의 공개 음성이나 합성 음성을 사용하세요. 비교용 파일에는 인식한 토큰 번호가 남습니다.
