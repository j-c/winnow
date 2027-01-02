# Research: Be Told When a Gist Is Ready

What was found out on 2027-01-02, and what follows from it. "Tried" means here, with throwaway code: in Chromium 159 on Linux and in .NET 10. "Read"
means in a standard, in documentation, or in the source of Chromium, Firefox or another program. No real push service, phone, Firefox or Safari was
used. What only those can show is in [R13](#r13-what-has-to-be-tried-on-a-real-phone).

## Short answers

| Question | Answer |
|---|---|
| Without a server that the internet can reach? | Yes. Winnow calls the push service, and the device is connected to the push service, not to Winnow |
| A new package? | No. .NET has everything for it, and the example of the standard comes out right ([R1](#r1-encryption-and-signature)) |
| New configuration? | None. The key is made from the session key that is there, or kept beside it ([R2](#r2-winnows-key-for-push-services)) |
| A message when Winnow is out of reach? | Yes, after about 3 seconds. Without the background script the browser still waited after 12 ([R7](#r7-pressing-a-notification)) |
| Is sharing from the phone slowed down? | In Chromium on a computer the script is not even asked. A phone has to confirm it ([R8](#r8-not-slowing-anything-down)) |
| What does Google learn? | Not the title. With Chrome, but the address of Winnow, from the browser itself ([R11](#r11-what-the-makers-of-browsers-learn)) |

## R1: Encryption and signature

A message is encrypted for one device (RFC 8291) and comes with a statement that is signed by Winnow (RFC 8292, "VAPID").

**Tried**: both in about 40 lines with the functions of .NET (`ECDiffieHellman`, `HKDF`, `AesGcm`, `ECDsa`). The example in appendix A of RFC 8291 comes
out byte for byte. The signature has the 64 bytes that the standard wants and is valid.

**Decision**: own code, in one class, with that example as a test.

**Not chosen**

- `WebPush` 1.0.13: brings BouncyCastle, a whole library of cryptography, for what .NET has itself.
- `Lib.Net.Http.WebPush` 3.3.1: two packages, and it would still leave the retries, the list of allowed addresses and the key to Winnow.

## R2: Winnow's key for push services

A browser ties its consent to one public key. If that key changes, every device has to be turned on again. So the key has to last as long as the data.

**Tried**: a key that is computed from a secret of 256 bits with HKDF. For 2000 secrets, the same secret always gave the same key, and .NET
works out the public half by itself.

**Decision**, along the lines of the session key (FR-023):

- With the secret `DataProtection:Key`, the key is computed from it. Nothing is stored, and there is no second secret to set up.
- Without it, Winnow makes one at the first need and keeps it in `{DataDirectory}/keys/notifications.key`, readable only by its own user.

Whoever changes the session key signs everybody out, and then also turns off notifications everywhere. The documentation says so. The settings notice
it, because the key is part of what a browser agreed to ([R9](#r9-turning-on-staying-on-turning-off)).

**Not chosen**: in the database, where it would stand beside the addresses of the devices that it protects. A secret of its own: one more thing to set up
(FR-025).

## R3: The contact in the signed statement

**Read**: RFC 8292 recommends a contact, as a web or mail address. Apple refuses a message without a proper one (`BadJwtToken`).

**Decision**: the address of the project, `https://github.com/j-c/winnow`, the same in every copy. FR-020 rules out the two others that come to mind, the
owner's mail address and the address of Winnow. A push service learns from it that this is a Winnow, and nothing about whose.

## R4: Which addresses Winnow may call

A browser gives Winnow the address to send to. Anyone with a session could enter another one, and make Winnow call machines in its own network (FR-021).

**Read**: the push services and their hosts, in Chromium's source and in the list that ntfy keeps for the same purpose.

| Host | Browser |
|---|---|
| `fcm.googleapis.com` | Chrome, and others that are built on Chromium |
| `updates.push.services.mozilla.com` | Firefox |
| `*.notify.windows.com` | Edge |
| `web.push.apple.com` | Safari, iPhone and iPad |

**Decision**: only these, only with https on its normal port, without user names in the address, and redirects are not followed. It is checked when a
device is turned on and again before each message, so that a shorter list in a later version counts for old devices too. Any other service:
notifications are "not possible" with this browser. No setting for it (YAGNI).

## R5: What is sent, and how it goes wrong

**What**: a small JSON with the item, the video, a title and one line of text. The server writes the line, so that the words are in one place, and the
device needs no table of verdicts. Three things can have happened, and not two: when a reprocessed video fails, its old gist stays, so "there is no
gist" would be wrong. The spec was changed for this (FR-003).

**Size. Read**: push services take 4096 bytes, but Firefox on Android only 2744. **Tried**: with a title of 500 characters, the most that Winnow keeps,
a message has up to 3224. **Decision**: a title longer than 200 characters is shortened. YouTube allows 100, and no device shows more.

**When to try again. Tried**, how .NET reports a failure:

| What happened | Exception | Had the message left? |
|---|---|---|
| Name unknown | `NameResolutionError` | No |
| Connection refused | `ConnectionError` | No |
| Connection not made in time, as behind a firewall that stays silent | `TaskCanceledException` | No |
| Sent, and no answer | `TaskCanceledException`, the same | **Yes** |
| Sent, and then cut off | `Unknown` | **Yes** |

The third and the fourth cannot be told apart by it. After the fourth, a second try could notify twice, which FR-004 forbids. **Decision**: Winnow notes
itself whether the message had begun to leave. If it had and no answer came, it is not sent again.

| Answer | What follows |
|---|---|
| 2xx | Done |
| 404, 410 | The device is gone and is forgotten (FR-014) |
| 429, 5xx, or the message never left | Again after 10 seconds, then after twice as long each time, at most an hour, or as the service asks. Given up after a day |
| Anything else, or no answer | Given up, and noted in the log |

What waits is only in memory. A restart loses it, which the spec accepts for the moment of finishing. This goes a little further: it also loses what has
been waiting for a push service that is out of reach. The spec now says so. A table for it would be a second queue, for a case in which the library
already has the answer.

**Urgency. Read**: Google holds back normal messages while a phone sleeps, and delivers urgent ones at once. **Decision**: `Urgency: high`, because each
of them shows something. That Chrome passes this on to Android is my assumption; the phone will show it.

**The log**. What .NET writes about its calls by default contains the whole address of a device, which is a secret (FR-023). **Decision**: a client of
its own without that logging, and one line of Winnow's own with the host and the reason.

## R6: Showing a notification

**Tried** in Chromium:

- A notification with the item as its `tag` replaces an older one about the same video, and none about another.
- **With a picture from an address that stays silent, the notification was not there after 8 seconds.** Chromium's source allows 90 seconds for it. Out
  of reach is exactly where notifications have to work (FR-016).

**Decision**: no picture of Winnow's own. The system shows the one of the browser or of the installed app.

**When Winnow is in view** (FR-005), the background script decides, because it can ask the browser whether a window of Winnow is visible. The server
could only look at open connections, and that of a laptop that was just closed looks open for a while.

Visible is not enough: the message page is visible too, and so is a page that has lost its connection, the settings, or another gist on a phone. None of
them shows that this gist is ready. The library does not show it either when a gist was made again, because its list does not say that it is being made
(`reprocessState` is only in the gist). **Decision**: the script asks the visible windows, in the way it asks one after a press (R7), and only a "yes"
keeps the notification back. A page says yes when it saw the change itself within the last minute. That needs nothing more in the notification. Without an
answer within half a second it is shown.

**Read**: browsers want a notification for every message. Chromium makes an exception while a page of that address is visible, and Firefox allows a few.
Safari makes none, and takes the permission away. **Decision**: in Safari the notification comes also while Winnow is in view. The script knows it by
the push service. The spec was changed for this.

**Not chosen**: Safari's own "declarative" messages, which need no script. Only Safari has them.

## R7: Pressing a notification

The address is that of the gist with a mark, `/items/{id}?notified`. Only for a marked address does the script do anything: it gives Winnow 3
seconds to answer, and otherwise shows a message that is kept on the device.

**Tried** in Chromium, with a limit of 4 seconds and under Winnow's own security policy:

| Winnow | Seen |
|---|---|
| In reach | The page, as always |
| Refuses | The message after 0.02 seconds |
| Takes the connection and stays silent | The message after 4.04 seconds, with the title, the suggestion and the link to YouTube |
| The same, without the mark | Still waiting after 12 seconds |

**Decision**

- **3 seconds**, because a phone also needs time to open the browser, and FR-017 counts from the press. "Try again" waits up to 15, because a VPN that
  was just connected can be slow. The phone has to confirm both.
- The answers 404, 502, 503 and 504 count as out of reach: they come from a proxy that cannot reach Winnow. Winnow itself answers every address of a
  gist with its page, also when there is no such gist (`Shell.cs`), so a 404 is never its own. Users of Traefik
  [report it](https://community.traefik.io/t/help-with-allowemptyservices-in-docker-swarm/26568) for a service in a swarm that is not running. That
  is not confirmed by its documentation, and the rule is right without it.
- The message is a page of its own with a script and two style sheets. They are kept on the device **when notifications are turned on**, and not
  for everybody. A device without notifications keeps nothing, as today.
- What the notification said is kept on the device from the press until the gist was opened. It is not put into the address, because that would end up
  in the log of a proxy.

**With a window of Winnow open**: the script asks it, and it answers at once, asks about unsaved words, and then loads the marked address. **Tried**: an
answer takes 1 ms. A window that does not listen, such as the sign-in, is given up after half a second, and a new one is opened. Loading the whole page,
instead of changing to the gist inside it, makes one way for both cases.

**Read**: browsers let a script open or focus a window only for a short time after the press (Chromium 10 seconds, Firefox 1). Half a second fits both.
They do not let it after a press that a test makes up, so a person has to try that ([R12](#r12-testing-it)).

**Not chosen**: opening the message page at once and letting it look for Winnow. It would be seen for a moment with each press, also when all is well.

## R8: Not slowing anything down

Today the script is empty, because Chrome on Android starts a script that handles requests before it opens an address, also for a shared video
([008, R4](../008-add-from-youtube/research.md#r4-an-empty-background-script)).

**Read**: since version 123, Chrome can be told in advance which addresses go past the script (`addRoutes`). Safari has it since 27, Firefox does not.

**Tried** in Chromium: with a rule that sends everything past it except marked addresses, the script was not asked for `/`, a gist, or a form sent to
`/add`. The browser's own record says the same (`workerStart: 0`, source `network`).

**Decision**: that rule. Without `addRoutes` the script is asked and answers nothing, so everything still works. Sharing exists only in Chrome on
Android, which has it.

## R9: Turning on, staying on, turning off

- **Turning on**: the browser asks its question by itself when the page subscribes, so there is one press and one question (SC-002). The server then
  sends the first notification and stores the device only if the push service took it (FR-011).
- **The old script**: **tried**, a page that was open since before the update still has the empty script, which would show nothing. Checking for a newer
  one took 1 second, and the new one took over at once. The section does that when it is opened, before the button can be pressed.
- **Staying on**: at each start on a device that has them on, the page asks the server whether it still knows the device.
  - It does: nothing happens.
  - It does not, and the address is the same: they were turned off from another device. The page ends the subscription. It never turns itself on again,
    or a lost phone could undo what the owner did (User Story 4).
  - The browser has changed the address: the page sends the new one and names the old one. Only if the server still knows the old one does it take the
    new one.
- **Which device is which**: a device is named by a hash of its address. It computes that itself, and the server never gives out another's.
- **Signing out**: the page turns them off before it signs out, and ends the subscription in the browser. If Winnow cannot be told, the push service
  reports the device as gone with the next message.

**Not chosen**: renewing from the background script (`pushsubscriptionchange`). It would need the session and the token against forged requests outside
of a page, for something that the next start does as well.

## R10: iPhone and iPad

**Read**: only for a website that was added to the Home Screen, from version 16.4. Winnow takes the link to its description as an app out of the page
everywhere except on Android (`installing.ts`), and without it, older versions add a mere bookmark.

**Decision**: the link stays on iPhone and iPad as well. 008 FR-030, which is the reason for taking it out, allows an offer to install only on Android.
The settings now say how to add Winnow to the Home Screen of an iPhone, so this is an exception to it, and both specs say so. Nobody has tried any of
this on an iPhone, and the settings do not promise it: they say what is missing there.

## R11: What the makers of browsers learn

| | Learns |
|---|---|
| From Winnow's messages | That there is one, when, how large, for which device, and the public address that Winnow calls from. That it is a Winnow ([R3](#r3-the-contact-in-the-signed-statement)) |
| From Chrome itself, when notifications are turned on | **Read**, in Chromium's source: it registers each website under an identifier that contains its address, such as `wp:https://winnow.example.com/#…`. Google therefore learns the address of a Winnow, though it cannot open it if it is private |
| From Firefox, Edge and Safari themselves | Not looked up. To be assumed the same |

Winnow cannot change what a browser tells its maker. The spec already asks for it in the documentation (FR-026). It now also says that FR-020 is only
about what Winnow sends.

## R12: Testing it

**Tried** in Chromium: the browser's tools for developers can hand a message to the script as if it had come from a push service. So everything
from there on can be tested without one. This needs the whole Chromium. The light one refuses notifications also when they are allowed, as it lacks
other things (008). The tests have both already.

| Part | How |
|---|---|
| Encryption | The example of the standard; and each test that sends reads the message again with the private key of an invented device |
| Sending | The calls end in the test and not in the network. A test fails if anything else is called |
| The script | Its rules in Vitest; in Chromium with messages from the tools for developers |
| The message page | In all three engines, with a Winnow that refuses and one that stays silent |
| The settings | In all three engines, with an invented subscription |
| A real push service; that a press opens or focuses a window; a phone; Safari | By hand ([quickstart](./quickstart.md)) |

## R13: What has to be tried on a real phone

Before the rest is built ([quickstart §1](./quickstart.md#1-the-trial-on-the-phone-before-the-rest-is-built)):

1. That a notification arrives outside of the network of its Winnow, also when the phone has been asleep.
2. That the message is there within 5 seconds of the press, with the browser closed before.
3. That sharing from YouTube takes as long as before (SC-007).
4. Whether a certificate of the owner's own authority is enough.
