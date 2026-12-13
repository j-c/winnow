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

### Recorded from live videos (2026-11-23, yt-dlp 2026.10.26)

| ID | Why it is here |
|---|---|
| `iG9CE55wbtY` | 20-minute talk. Human `en` captions plus 63 human translations; auto-captions with `en-orig`. Translations must never be chosen. |
| `C961WfHIkk4` | 35-second short. **Auto-generated captions only**, and almost no speech (`[Music]`, `[Applause]`, "n", "oh"): the insufficient-speech case. Auto-caption json3 has window-definition events, newline-only `aAppend` events and overlapping spans. |
| `RTbQKDy-umg` | Non-English (German) video with human `de` captions. |
| `jNQXAC9IVRw` | 19-second video whose **language is not reported** (`null`), with two human tracks (`en`, `de`) and legacy auto keys without `-orig`. |
| `kaf51btxK2A` | Language `de-DE`. Human track key is `de-DE-A98L2PYZtXg` (language plus a suffix); auto-captions list two originals (`en-US-orig`, `de-orig`) and an empty `de-DE`. |
| `kXxdN0xAvdc` | 12-hour video with no captions; its only "subtitle" is the `live_chat` pseudo-track, which must be ignored. |
| `2hJkprFnzhY` | 2 h 54 min video (10,429 s) with human `en` and `en-orig`. Metadata only. |
| `aaaaaaaaaaa` | A video that does not exist: `This video is unavailable`. |

### Hand-written (not recorded)

These situations cannot be reproduced on demand, so the files contain the message
`yt-dlp` prints for them (taken from its extractor behaviour). They are fixtures for the
**error classifier**, so they should be re-checked against the current `yt-dlp` when it
is upgraded.

| ID | Situation |
|---|---|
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
replacement with the same characteristics (see the table) and update the list at the top
of `RecordYouTubeFixtures.cs` and this table. Long transcripts for sectioning tests are
generated in code, not stored.
