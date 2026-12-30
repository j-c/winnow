# Validation: Add a Video Straight From YouTube

What was gone through by hand or measured before the release, and what came out. Automated tests are not listed one by one.

## T001: before the first change (2026-12-30)

The unchanged code, commit `6350739` on `main`.

| Tests | Passed | Failed |
|---|---|---|
| Core | 647 | 0 |
| Infrastructure, with SQLite and PostgreSQL | 390, one skipped as always | 0 |
| Web | 488 | 0 |
| Interface (Vitest) | 427 | 0 |

Line coverage of `src/` was 100%. The browser tests in Chromium, Firefox and WebKit and the formatting checks were not run again here: they had passed
on GitHub for this very commit.

## T002: a throwaway page on the owner's phone (2026-12-30)

A page that is described like Winnow, behind a reverse proxy with HTTPS, opened in Chrome on Android, and then also in Edge on Android.

**In Chrome**, rows 1 to 6 of [quickstart §1](../quickstart.md#1-the-trial-on-the-phone-before-the-rest-is-built) came out as expected, as far as a page
that keeps nothing can show it.

| Question | Answer |
|---|---|
| Does it install? | Yes. It opened as an app of its own, without the browser's bar |
| Is it in the share menu of the YouTube app? | Yes. A video was shared to it |
| What arrives? | A form, `application/x-www-form-urlencoded`: the name of the video in `title`, and only the link in `text`. There was no `url` |
| How does the link look? | `https://youtube.com/watch?v=…&si=…`, without `www`, and not `youtu.be` |
| `Sec-Fetch-Site` | `same-origin`, with the page's own address as `Origin`. So it counts as sent by the owner |
| Does the session cookie come along? | Yes, with `SameSite=Lax` |
| Opened from the home screen, without a share | `cross-site`, and the cookie comes along. This does not matter for `/add`, which is not opened that way |
| Where does going back lead? | To the video in the YouTube app |
| What happens to text that was not saved? | Tried with the real Winnow, see T023 |

**In Edge**, row 2 failed. Edge installed the page, which then opened as an app of its own, but it was not in the share menu, and no share arrived. What
an app takes from the share menu is told to Android by the browser that installs it, so Winnow has no way to change that.

## T023: the real Winnow on the owner's phone (2026-12-30)

A copy of the branch with invented gists, at the same address, installed with Chrome on Android. The rows are those of
[quickstart §1](../quickstart.md#1-the-trial-on-the-phone-before-the-rest-is-built).

| Row | Result |
|---|---|
| 1 to 4: install, find it, share, "Added" | As expected. No time was written down |
| 5: go back | To YouTube again |
| 6: the same video again | Its gist opens |
| 7: unsaved text | It is gone, and the phone does not ask. The owner does not mind |
| 8: share while signed out, then sign in (`forms`) | That video is added after the sign-in, and the next one at once, without another sign-in |
| 9: no connection | The browser says that it cannot connect to the site |

## All tests of the phone part (2026-12-30)

Run on a copy of the branch without the browser button.

| Tests | Passed | Skipped | Failed |
|---|---|---|---|
| Core, Infrastructure, Web and Interface | 2,078 | 1 | 0 |
| Chromium | 685 | 0 | 0 |
| WebKit | 682 | 3 | 0 |
| Firefox | 682 | 3 | 0 |

Line coverage of `src/` was 100%.

## The browser button in Edge, a first try (2026-12-30)

The owner loaded the button into Edge on a PC by hand, with the copy of T023 and `forms`, on the real YouTube. This is not yet the whole of
[quickstart §3](../quickstart.md#3-by-hand-once-before-the-release), which follows with the finished version.

| Question | Answer |
|---|---|
| Is "Add to Winnow" in the right-click menu? | Yes, on all pages of YouTube that were tried |
| Added while signed out? | Yes, after the sign-in |
| Added while signed in? | Yes, two videos. A third try was a video that was there already, and it was not added again |
| How long did Winnow take to answer? | 26 ms for a new video, 4 ms for one that was there |
| Does the small window open by itself? | Yes, see T045 |
| Does anything in the settings offer to install Winnow on a PC? | No, since the button is only there on Android |

## T045: the finished version, in Edge and on the phone (2026-12-30)

With the button downloaded from the settings, and Winnow installed from there. "As expected" is what the owner said about each whole round. No times were
written down.

| Tried | Result |
|---|---|
| Edge: the newer button over the old folder, then reloaded | As expected: it still knew the address |
| Edge: "Add to Winnow" on a video in a list | As expected: added, and the small window opened by itself |
| Edge: the button on the page of a video that plays | As expected: added, and the video played on |
| Edge: a right-click on an advertisement | As expected, where there was one: no entry |
| Phone: Winnow opened in Chrome after the app was uninstalled | As expected: nothing offered to install it |
| Phone: "Install Winnow" in the settings, then a share from the YouTube app | As expected: Chrome asked, and the video was added |
| Chrome on a PC | **Not tried by hand**: the owner has none, and accepts that. The automatic tests run in Chromium, which both browsers are built on |
