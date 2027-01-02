# Feature Specification: Add a Video Straight From YouTube

**Feature Branch**: `008-add-from-youtube`

**Created**: 2026-12-30

**Status**: Implemented (2026-12-31), released as v0.8.0; what was tried is in [validation.md](./checklists/validation.md)

**Input**: User description: "Next spec are ways to easily add a YouTube video to Winnow directly from YouTube. For the desktop, I'm thinking something
along the lines of a browser extension (Edge or Chrome), and on the Android phone, probably something via the share. I don't know if either are
possible, feasible, or if they should even be in this repo. I want you to help me work those questions out, along with the implications or additional
development we'd need (e.g.: what happens if we enable authentication)." What was found out about these questions is in
[research.md](./research.md).

## Clarifications

### Session 2026-12-30

- Q: When Winnow cannot be reached while I share a video from the phone, is the video kept there and added later, or am I only told? → A: Only told that it
  was not added. I share it again.
- Q: How does the browser button get into the browser? → A: By hand, from a download with each version. A store can come later.

## User Scenarios & Testing *(mandatory)*

In this spec, the **browser button** is the small addition to a desktop browser that the owner installs, with its button in the toolbar and its entry in
the right-click menu. **Sharing** means the share menu of an Android phone.

### User Story 1 - Send a video from the phone's share menu (Priority: P1)

I scroll through the YouTube app on my phone and see a video of forty minutes that may be worth it. I press Share and choose Winnow. Winnow opens, and
the video is at the top of my library, already being worked on. I go back to YouTube and scroll on.

**Why this priority**: On a phone, adding a video is the most work today: share, copy the link, change to Winnow, press the field, paste, press "Get
gist". That is enough to not do it.

**Independent Test**: On an Android phone with Winnow installed from the browser, share a video from the YouTube app to Winnow. The video is in the
library without anything having been copied or typed.

**Acceptance Scenarios**:

1. **Given** Winnow is open in the phone's browser, **When** I install it, **Then** it stands among my apps with its own name and icon, and in the share
   menu of the YouTube app.
2. **Given** a video in the YouTube app, **When** I share it to Winnow, **Then** Winnow opens, says that the video was added, and shows it at the top of
   the library with its live status.
3. **Given** a video that is in the library already, **When** I share it, **Then** its gist opens, as with a pasted link, and nothing is made again.
4. **Given** something without a video, such as a channel, a playlist or a web page, **When** I share it to Winnow, **Then** Winnow says that it found no
   YouTube video in it, shows what it was given in the field for links, and adds nothing.
5. **Given** a video that I have just shared, **When** I reload that page or come back to it, **Then** the video is not submitted again, even if I have
   deleted it meanwhile.
6. **Given** a phone that cannot reach Winnow, **When** I share a video, **Then** I can see that Winnow was not reached, nothing is kept on the phone,
   and sharing it again later adds it.

---

### User Story 2 - Add a video on the computer without leaving YouTube (Priority: P1)

I look through YouTube's start page on my computer. Three videos could be something. I right-click each of them and choose "Add to Winnow". I stay
where I am, and a small sign tells me each time that it worked. Later I open Winnow, and three gists are waiting.

**Why this priority**: Winnow is there to decide before watching, and that decision is made where the videos are listed. Today each of them has to be
opened or its link copied.

**Independent Test**: With the browser button installed in Edge and in Chrome, right-click three videos in a list on YouTube and add them. YouTube's
page is never left, and all three are in the library.

**Acceptance Scenarios**:

1. **Given** a list of videos on YouTube, **When** I right-click the picture or the title of one and choose "Add to Winnow", **Then** that video is
   added, and the page stays as it was.
2. **Given** the page of a video, **When** I press the button in the toolbar, **Then** the video of that page is added, and it plays on.
3. **Given** a video that was just added, **Then** I see within 3 seconds that it was, and can open it in Winnow with one press.
4. **Given** a video that is in the library already, **When** I add it, **Then** I am told so, and can open its gist with one press.
5. **Given** a page or a link that is not a YouTube video, **Then** the right-click menu has no entry of Winnow, and the button in the toolbar says that
   there is no video here.
6. **Given** Winnow cannot be reached, **When** I add a video, **Then** I am told that it was not added, and why.

---

### User Story 3 - It still works when Winnow asks who I am (Priority: P1)

I have switched on sign-in for my Winnow. On the phone and on the computer everything is as before, because I am signed in there anyway. After my
holidays the session is over: I share a video, Winnow asks me to sign in, and then adds that video without my having to share it again.

**Why this priority**: The owner plans for sign-in. Without this story, switching it on would break the other two, or tempt somebody to make a hole
in it for them.

**Independent Test**: With each way of protection (none, username and password, sign-in through a provider), add a video from the phone and from the
computer, once signed in and once signed out.

**Acceptance Scenarios**:

1. **Given** sign-in is on and I am signed in to Winnow in that browser, **When** I share a video or use the browser button, **Then** the video is
   added without a question.
2. **Given** I am signed out, **When** I share a video from the phone, **Then** I get the sign-in, and after it that same video is added.
3. **Given** I am signed out, **When** I use the browser button, **Then** it says that I have to sign in, one press opens Winnow's sign-in, and after it
   that same video is added.
4. **Given** I am signed out and do not sign in, **Then** nothing is added, and nothing about my library can be seen.
5. **Given** any website that is not mine, **When** it sends my browser to Winnow with a video, **Then** nothing is added unless I confirm it.

---

### User Story 4 - Set up the browser button (Priority: P2)

I open Winnow's settings on my computer. They tell me how to get the browser button and how to put Winnow on my phone. I install the button, it
already has the address of my Winnow, and once I agree it tells me whether it reached it.

**Why this priority**: It is needed once for each browser. Every copy of Winnow has its own address, so the button has to bring it along.

**Independent Test**: On a browser that has never seen the button, follow the instructions from the settings page until a video is added, with nothing
else to look up.

**Acceptance Scenarios**:

1. **Given** the button was just installed, **When** I press it, **Then** it shows the address that I downloaded it from, and asks
   whether to use it before anything else.
2. **Given** I use this address or enter another one, **When** the browser asks whether the button may use it and I agree, **Then** I am told whether Winnow answers there,
   and whether I am signed in.
3. **Given** I enter an address at which there is no Winnow, **Then** I am told so and can correct it.
4. **Given** Winnow's address changes, **When** I change it in the button, **Then** it uses the new one and no longer has access to the old one.
5. **Given** the settings page, **When** I follow it to the download, **Then** I get the browser button of the version that my Winnow has, and steps for
   Edge and for Chrome.
6. **Given** a newer version of the button, **When** I put it in the place of the old one as described, **Then** it works without my entering the address
   again.
7. **Given** a phone on which Winnow cannot be installed, **When** I read the settings page, **Then** it says what is missing, such as a secure address.
8. **Given** a phone that can install Winnow, **When** I use Winnow, **Then** nothing offers me the installation. **When** I press "Install Winnow" in the
   settings, **Then** the browser asks whether to install it. **Given** a computer, **Then** there is no such button, and the browser offers nothing.

### Edge Cases

- The shared text has more than the link, such as the title of the video: the link is found in it. If it has several, the first one of a video counts.
- The link stands where the phone puts a title, and not in the text: it is found there as well.
- The link has additions for tracking, a playlist or a start time: they are ignored, as with a pasted link.
- Shorts, live streams, YouTube Music and the mobile site: what counts as a video link is the same as for a pasted one, everywhere.
- The same video is added twice quickly, or from the phone and the computer at once: it is there once.
- A video cannot be summarised, for example because it has no captions: it was added all the same. Winnow says why there is no gist, as today.
- Something is unsaved in the installed app when a video is shared to it: it is lost, and the phone does not ask. The owner accepts this (2026-12-30).
- Somebody presses "Add to Winnow" on an advertisement: there is no entry, because its link does not lead to a video of YouTube.
- YouTube's own player has a right-click menu of its own: the button in the toolbar is the way there.
- A login of another program stands in front of Winnow (`none` with a proxy that asks who I am): the browser button gets that login instead of
  Winnow. It says that a sign-in is needed, and not that Winnow is broken. On the phone that login may lose what was shared. Winnow then says that nothing
  arrived, and the video has to be shared again.
- Two videos are shared while signed out: after the sign-in the last one is added. For the other one Winnow asks, if its page is still open.
- The browser blocks cookies of other sites: the button still works, or says that the browser keeps it from using the session.
- Private windows: the button is not there unless the owner allows it in the browser.
- The button is older than Winnow, or the other way round: adding a video still works, or the button says that it has to be updated.
- The phone has two copies of Winnow installed: each is an entry of its own in the share menu.
- Winnow's name or icon changes: the installed app may show the old one for some days.

## Requirements *(mandatory)*

### Functional Requirements

**Adding, wherever it comes from**

- **FR-001**: What a video link is, what happens with one that is there already, and what the messages say MUST be the same for a pasted link, a shared
  one and the browser button.
- **FR-002**: Only the link of the video, or on the phone what the YouTube app shares, MUST be sent to Winnow. Nothing else about the page, the
  owner's YouTube account or what they watch MUST be read, sent or stored.
- **FR-003**: An added video MUST be worked on like any other. The owner MUST NOT have to wait for the gist or keep a page open.
- **FR-004**: Every try MUST end in one of these, and the owner MUST be able to tell which: added, already there, not a video, sign-in needed, or not
  added because Winnow could not be reached. A video MUST NOT be lost without a word.
- **FR-005**: Each try MUST add at most one video and at most once. Reloading, going back and restoring a closed page MUST NOT add it again.

**The phone**

- **FR-006**: On an Android phone, the owner MUST be able to install Winnow from Chrome. The installed app MUST have Winnow's name and icon, and
  MUST do everything that Winnow does in the browser.
- **FR-030**: Winnow MUST NOT offer its installation by itself, and MUST keep the browser from doing so where the browser allows that. The offer comes
  only from a button in the settings, and only on Android. On a computer installing would add nothing, because there is no share menu: there
  Winnow MUST NOT offer it at all, and MUST NOT describe itself as an app (the owner's wishes, 2026-12-30).
  *From [spec 011](../011-video-notifications/spec.md) on, the settings also say how to add Winnow to the Home Screen of an iPhone or iPad, because
  notifications need it there.*
- **FR-007**: The installed app MUST stand in the phone's share menu and take a shared video with that one press.
- **FR-008**: The link MUST be found wherever the sharing app puts it, in the text or in the title, with other words around it.
- **FR-009**: After a new video was shared, Winnow MUST show the library with that video in it, and say that it was added. A known one MUST open its gist.
  *Since [spec 009](../009-library-search/spec.md) this also clears a search, which the new video would not fit.*
- **FR-010**: When Winnow cannot be reached at the moment of sharing, the owner MUST be able to see that. The message of the browser is enough. Winnow MUST
  NOT keep the video on the phone or add it later by itself. Loading that page again once Winnow can be reached MAY add it, because it was not added
  before.
- **FR-011**: Nothing about the installed app MUST change how Winnow behaves for those who do not install it.

**The computer**

- **FR-012**: The browser button MUST work in current Edge and Chrome on a computer, and MUST be the same one for both.
- **FR-013**: It MUST offer "Add to Winnow" in the right-click menu of every link to a YouTube video, on YouTube's pages and on others, and only there.
- **FR-014**: The button in the toolbar MUST add the video of the page that is open. The address of a page that is not a video MUST NOT be sent to Winnow.
- **FR-015**: The owner MUST stay on the page. What became of the try (FR-004) MUST be shown as soon as it is known, MUST NOT rely on colour alone, and
  MUST be there for a screen reader.
- **FR-016**: It MUST ask the browser only for what it needs: the address of the owner's Winnow, and the page on which the button is pressed. It MUST NOT
  ask for access to YouTube or to all websites, and MUST NOT change YouTube's pages.
- **FR-017**: The browser button MUST suggest the address of the Winnow that it was downloaded from (the owner's wish, 2026-12-30), and MUST NOT use it
  before the owner agrees. The owner MUST be able to enter another one. The address MUST be kept only in that browser and in that download, and MUST NOT be
  part of what is published. An address that is kept already MUST NOT be replaced by a newer download. No other website may choose the address.
- **FR-018**: It MUST be installable by hand from a download, in Edge and in Chrome, without a store and without an account. Putting a newer version in the
  place of an older one MUST keep the address of Winnow.
- **FR-019**: The settings page MUST lead to the download of the version that fits this Winnow, and MUST say how to install and update the browser button,
  and how to install Winnow on a phone. Before the steps it MUST say, in a sentence or two, what installing does and why one would want it (the owner's
  wish, 2026-12-30).

**Protection**

- **FR-020**: With every way of protection (`none`, `forms`, `oidc`), adding from the phone and from the browser button MUST work, and MUST need exactly
  the session that Winnow's own pages need. Neither MUST be an exception to the sign-in.
- **FR-021**: The browser button MUST use the session that the owner has in that browser. It MUST NOT ask for a password, and MUST NOT keep a password,
  a session or any other secret.
- **FR-022**: When a sign-in is needed, the video MUST be kept until it is done and then be added, without being shared or chosen again. Where Winnow is
  used without a secure address, the browser does not say who sent the video, and Winnow MAY ask for one press after the sign-in.
- **FR-023**: A website that is not Winnow MUST NOT be able to add a video by leading the owner's browser to an address of Winnow. In that case Winnow MUST
  show the link and add it only when the owner presses a button. This MUST hold with every way of protection, also with `none`, and also when a sign-in
  came in between: FR-022 is for what the owner shared or chose, and not for what a website sent.
- **FR-024**: Other websites MUST NOT be able to learn from Winnow or from the browser button whether a video is in the library, or whether the owner is
  signed in.

**Everything else**

- **FR-025**: The browser button MUST be part of Winnow's repository, be covered by the same checks, and be published with the same version.
- **FR-026**: The documentation MUST say what a deployment needs for each way (FR-006 needs a secure address that the phone trusts; the browser button
  does not), what Google learns when Winnow is installed on a phone, and what to do when a proxy with its own login stands in front.
- **FR-027**: Everything new in Winnow MUST be usable with the keyboard and a screen reader, and MUST meet WCAG 2.2, level AA, in light and dark
  (004 FR-032).
- **FR-028**: Everything that the browser button uses MUST be part of the documented HTTP API or of Winnow's documented addresses.
- **FR-029**: Tests, examples and pictures MUST use invented addresses, such as `winnow.example.com`, and freely licensed videos that were not chosen
  from a real person's copy (constitution, Principle VI). The default tests MUST NOT need YouTube.

### Key Entities

Winnow's database gets nothing new: what is added is an item like any other.

- **Shared text**: what the phone hands over, with a link somewhere in it. It is used once and not stored.
- **Address of Winnow**: where the browser button finds its Winnow. Kept in that browser only.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: From a video in the YouTube app to that video in Winnow it takes at most 4 presses, and nothing is copied or typed. Today it is 6, with a
  change of app and a paste.
- **SC-002**: From a video in a list on the computer to that video in Winnow it takes 2 presses, and the page is not left.
- **SC-003**: In 19 of 20 tries with a reachable Winnow, the owner knows within 3 seconds of the last press that the video was added.
- **SC-004**: In a trial of all ways of protection, signed in and signed out, on the phone and on the computer, no video has to be shared or chosen a
  second time because of the sign-in.
- **SC-005**: In a trial with a foreign website that leads to Winnow in every way that a page can, no video is added without a press by the owner.
- **SC-006**: Somebody who has never done it gets from the settings page to the first video added in under 5 minutes, on each of the two devices.
- **SC-007**: When the browser button is installed, the browser names no access to YouTube or to all websites.

## Assumptions

**Decided without asking, and easy to change now**

- **The button in the browser stays out of the way.** It does not open Winnow after adding, because the owner collects while they look around. On the
  phone Winnow does open, because the phone leaves no other choice.
- **The browser button lives in this repository** (FR-025). It speaks to Winnow only, so both change together, and one set of tests can try them
  together. A repository of its own would be worth it if others built on it, or if it had versions of its own.
- **Nothing is added to YouTube's pages**: no buttons beside the videos and no verdicts on their pictures. That would need access to everything on
  YouTube, and would break whenever YouTube changes its pages.
- **No tokens for the API.** Both ways run in a browser that has a session. Tokens are for programs without one, such as a command line
  (constitution, Principle VI), and come with the first of those.

**From the inputs**

- No store for now (Clarifications). The owner turns on the browser's developer mode, updates by hand, and may be reminded by the browser that such an
  extension is installed. Nothing in the button should stand in the way of a store later.
- Edge and Chrome on a computer, and Chrome on Android. Firefox and Safari are not covered. On Android, Edge installs Winnow too, but it is then not in
  the share menu (tried on 2026-12-30). Winnow has to be installed with Chrome, whichever browser is used otherwise.
- iPhone and iPad are left out: Safari does not let a web app into the share menu, so it would take an app of its own. Pasting works there as today.
- The phone reaches Winnow in the way that it does today. Making Winnow reachable from outside is up to the deployer.
- One owner and one copy, as in every spec before. The browser button knows one Winnow.
- Adding many videos at once, such as a playlist, stays out, and so do other kinds of content.

**To be tried on the owner's phone before the rest is built**

- That Android really installs a Winnow which only the owner's network can reach, and puts it into the share menu. Chrome's source speaks for it, but
  what Google's server does with the request is not public. If it does not, User Story 1 needs another way, and the others are not affected.
- That the phone's browser marks a share as coming from Winnow's own app. If it does not, Winnow asks for one press each time (FR-023).
- What the YouTube app shares, where "back" leads after sharing, and what happens to unsaved text in the open app.

**What this changes in earlier specs** (to be noted there when it is built)

- 001 FR-030 (every page needs a session): the address that takes a shared video also answers without one, but then only leads to the sign-in;
  004, `contracts/ui.md` (Winnow's addresses), by that address; 007 FR-028 (nothing shown for settings), by FR-019, which adds only
  the two instructions.
