# Test fixtures

Fixtures are plain files. The default test suite never uses the network: it only reads
what is stored here. Recording is a separate, manual step.

## `youtube/`

Files are keyed by YouTube video ID.

| File | Meaning |
|---|---|
| `<id>.info.json` | Output of `yt-dlp --dump-single-json --skip-download`, **trimmed** to the fields Winnow reads (video details and the caption-track listing). URLs and format lists are removed. |
| `<id>.<track>.json3` | The caption track `<track>` downloaded with `--sub-format json3`, **cut to the first N events**. |
| `<id>.error.txt` | What `yt-dlp` printed to stderr when it failed for this video. |

### Recorded from live videos (2026-12-13)

Only videos their publisher released under **Creative Commons Attribution**, because these files are public. Who made them and
what was changed is in [ATTRIBUTION.md](./ATTRIBUTION.md). The recorder skips a video without that licence, and a test checks the
committed files.

| ID | Why it is here |
|---|---|
| `Jcl3--cbULk` | 26-minute talk with human `en` captions; auto-captions with `en-orig`. The main fixture. |
| `aqz-KE-bpKQ` | Film without dialogue. **Auto-generated captions only**: `[music]` and 19 invented words ("Heat."), just under the limit of 20, so the insufficient-speech case. Auto-caption json3 has window-definition events and newline-only `aAppend` events. |
| `z04waXBXrAM` | Non-English (German) video with human `de` captions. |
| `iufG3-wrFHA` | 92-second video whose **language is not reported** (`null`), with a human `en` track. |
| `XUY01kW8p2o` | Language `en-US`. Human track key is `en-ehkg1hFWq8A` (language plus a track id). |
| `1Q8s16b39q8` | English video whose five human tracks are all translations: the automatic `en-orig` must be chosen. |
| `aaaaaaaaaaa` | A video that does not exist: `This video is unavailable`. |

### Hand-written (not recorded)

These situations cannot be reproduced on demand, so the `.error.txt` files contain the message
`yt-dlp` prints for them (taken from its extractor behaviour). They are fixtures for the
**error classifier**, so they should be re-checked against the current `yt-dlp` when it
is upgraded.

| ID | Situation |
|---|---|
| `NoCaptions1` | Video details with no captions; the only "subtitle" is the `live_chat` pseudo-track, which must be ignored |
| `PrivateVid1` | Private video |
| `Removed0001` | Removed by the uploader |
| `PremiereVd1` | Premiere that has not aired |
| `LiveUpcmg01` | Live event that has not begun |
| `AgeRestrct1` | Age-restricted |
| `GeoBlocked1` | Region-blocked |
| `BotCheck001` | YouTube asks the client to prove it is not a bot (treated as blocking) |
| `RateLimit01` | HTTP 429 |

### Re-recording

```bash
# needs a yt-dlp binary; the script uses it as given
dotnet run tests/Fixtures/RecordYouTubeFixtures.cs -- --yt-dlp /path/to/yt-dlp --out tests/Fixtures/youtube
```

### Full recordings for the evals

The fixtures here are shortened on purpose. The evals need whole transcripts, which belong to the people who made the
videos, so they are recorded into a git-ignored folder and never committed:

```bash
dotnet run tests/Fixtures/RecordYouTubeFixtures.cs -- --yt-dlp /path/to/yt-dlp --samples evals/Winnow.Evals/samples.json --out evals/recordings
dotnet run --project evals/Winnow.Evals -- --captions evals/recordings
```

Videos can disappear or change their captions over time. If one does, pick a
replacement with the same characteristics (see the table), never one from your own or
anyone else's library, and update the list at the top of `RecordYouTubeFixtures.cs` and
this table. Long transcripts for sectioning tests are generated in code, not stored.
