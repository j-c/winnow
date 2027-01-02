# Feature Specification: Be Told When a Gist Is Ready

**Feature Branch**: `claude/sharp-planck-6kiqca`

**Created**: 2027-01-02

**Status**: Draft

**Input**: User description: "Next spec is a browser push notification when a video is processed. Can this be done without an internet facing server?"
The answer is yes: Winnow has to reach the internet, and the internet does not have to reach Winnow.

## Clarifications

### Session 2027-01-02

- Q: May a notification carry the video's title, encrypted, through the push service of the browser's maker? → A: Yes, include the title. Principle VI of
  the constitution was amended for it (version 1.5.0).
- Q: Should it also show the suggested verdict (watch, skim or skip)? → A: Yes, include the verdict. The same amendment allows it.
- Q: Does it have to work for a Winnow that has no public address, and is opened only from its own network or through a VPN? → A: Yes.
- Q: What do the settings show at an address without https? → A: Notifications and the app for the phone, both greyed out and marked as not available. That
  is the spec after this one ([backlog](../../docs/backlog.md#what-the-settings-offer-without-a-secure-address)).
- Q: When a pressed notification finds Winnow out of reach, can one go straight to the video on YouTube from there? → A: Yes, the message has a link to the
  video. The notification itself has no button for it.
- Q: If notifications stop getting through later on, where does the owner find out? → A: Only in the server's log.
- Q: Does the gist open by itself once Winnow can be reached again? → A: No, only when "Try again" is pressed.

## User Scenarios & Testing *(mandatory)*

In this spec, a **device** is one browser on one computer or phone, or Winnow installed there. Two browsers on one computer are two devices. The **push
service** is run by the maker of the browser. It is the only way to reach a browser in which Winnow is not open. **Out of reach** means that a device
cannot open Winnow at the moment, for example because it has left the network that Winnow is in and the VPN is off.

### User Story 1 - Know that a gist is ready without looking (Priority: P1)

I share two long videos to Winnow and put the phone away. A few minutes later it tells me that both gists are ready. For one it suggests to skip it, and I
leave it at that. For the other it suggests to watch it. I press that one, and the gist is open.

**Why this priority**: Winnow works while its owner does something else, but today they have to come back and look whether it is done. This is the whole
feature; the other stories make it safe to rely on.

**Independent Test**: With notifications on, add a video, close Winnow, and wait. The notification comes, and pressing it opens that gist.

**Acceptance Scenarios**:

1. **Given** notifications are on for this device and Winnow is closed, **When** a gist is ready, **Then** a notification shows the title of the video,
   that its gist is ready, and what Winnow suggests: watch, skim or skip.
2. **Given** that notification, **When** I press it, **Then** the gist opens, in the window of Winnow that is there already, or else in a new one.
3. **Given** a video for which there can be no gist, **When** Winnow gives up on it, **Then** the notification says that there is no gist, and pressing it
   opens the video's page in Winnow, which says why.
4. **Given** a temporary failure that Winnow will try again by itself, **Then** there is no notification until it is over.
5. **Given** I added three videos, **When** they are done, **Then** each has a notification of its own, and none takes the place of another.
6. **Given** I am looking at the library or at that gist on this device, **When** the gist is ready, **Then** this device shows no notification, because
   the page shows it already. My other devices show theirs. (Not in Safari, and for a gist made again only on its own page: FR-005.)
7. **Given** a gist that I had made again with "Reprocess", **When** it is ready or has failed, **Then** I am told in the same way. If it failed, the
   notification says that it could not be made again, because the old gist is still there.
8. **Given** a suggestion to skip that was a close decision, **Then** the notification says that it was a close call, as the library does.
9. **Given** a gist that I have rated, **When** it was made again, **Then** the notification says that it is ready and suggests nothing, because my own
   verdict counts.

---

### User Story 2 - Turn notifications on for this device (Priority: P1)

In the settings, under System, I press "Turn on notifications". The browser asks whether Winnow may, I allow it, and a first notification appears that
says it works. My laptop stays silent, because I have not turned them on there.

**Why this priority**: Without it there are no notifications. Nothing may be sent through a push service before the owner has chosen that.

**Independent Test**: On a device that has never had them, turn notifications on, see the first one arrive, turn them off, and add a video. Nothing comes.

**Acceptance Scenarios**:

1. **Given** a new Winnow, or a new device, **Then** notifications are off, and nothing asks me about them outside of the settings.
2. **Given** they are off, **When** I open the settings, **Then** I read what I would get, and that it goes through a service of the browser's maker that
   cannot read it, before I turn them on.
3. **Given** I turn them on and allow them in the browser, **Then** a first notification comes the same way as all later ones, and the settings say that
   they are on for this device.
4. **Given** I do not allow them in the browser, or did so earlier, **Then** the settings say that the browser blocks them and where to change that.
5. **Given** the first notification cannot be sent, **Then** the settings say so and why, and notifications are off.
6. **Given** they are on, **When** I turn them off, **Then** this device gets no more, and the others stay as they are.
7. **Given** a browser or an address with which it cannot work, **Then** the settings say what is missing: an address with https, or on an iPhone or
   iPad that Winnow has to be added to the Home Screen first.

---

### User Story 3 - Press a notification while Winnow is out of reach (Priority: P1)

I am on the train, and my Winnow can only be reached from its own network. The notification comes all the same. I press it, and Winnow says that it
cannot be reached from here, and that I may have to connect to its network or VPN. I do that, press "Try again", and read the gist.

**Why this priority**: The notification comes from the push service, so it arrives where Winnow cannot be reached. For a Winnow in a private network that
will happen often. An endless wait or the browser's own error would look as if Winnow were broken.

**Independent Test**: With notifications on, take the device out of reach but leave it on the internet, and let a gist be made. Press the notification,
read the message, bring Winnow back into reach, and press "Try again".

**Acceptance Scenarios**:

1. **Given** Winnow is out of reach and the device is on the internet, **When** a gist is ready, **Then** the notification comes, with the title and the
   suggestion.
2. **Given** that notification, **When** I press it, **Then** I see within 5 seconds that Winnow cannot be reached, what the notification said, and what
   I can do: connect to the network or the VPN that it is in and try again, or open the video on YouTube.
3. **Given** that message, **When** Winnow is in reach again, **Then** nothing happens by itself. **When** I press "Try again", **Then** the gist opens.
4. **Given** that message, **When** I press the link to the video, **Then** it opens on YouTube, without Winnow having been reached.
5. **Given** the device was without internet when the gist got ready, **When** it is back within a day, **Then** the notification comes then.

---

### User Story 4 - Stop the notifications of a device that I no longer have (Priority: P2)

I have lost my phone. On the laptop I open the settings, see that notifications are on for two other devices, and turn off all but this one.

**Why this priority**: A title says something about its owner, and so does a suggestion made for their taste. Both show on a locked screen. It has to be
possible to stop that without the device. It is needed rarely.

**Independent Test**: Turn notifications on for two devices, turn off the other one from the first, and add a video. Only the first is told.

**Acceptance Scenarios**:

1. **Given** notifications are on for other devices, **When** I open the settings on any device, **Then** I see for how many.
2. **Given** that, **When** I press "Turn off on all other devices" and confirm it, **Then** only this device gets notifications from then on, if they
   were on for it.
3. **Given** I sign out on a device, **Then** it gets no more notifications, until I turn them on there again.

### Edge Cases

- The title is not known, because the captions could not be fetched: the notification has the link in its place, as the library does.
- The gist is ready, but there is no suggestion, because making it failed: the notification says that the gist is ready and leaves the suggestion out.
- Winnow is open and in view, but has lost its connection, or shows something else: the notification comes, because the page cannot say it or does not.
- A video is deleted before it is done: no notification. It is deleted after: pressing the notification leads to the page that says there is no such gist.
- The session is over when I press a notification: Winnow asks me to sign in and opens the gist after it.
- The session is over and I have not signed out: notifications still come. They would otherwise stop after some weeks without a word.
- The push service cannot be reached or refuses for a moment: Winnow tries again for a while. The gist is made and shown all the same.
  What is still waiting when Winnow is restarted is lost.
- Notifications stop getting through for good, for example because a firewall now blocks the push service: the server's log says so. The settings still say
  that they are on, because they are.
- The push service says that a device is gone, for example because Winnow's data was deleted in that browser: Winnow forgets the device.
- The browser changes the way to reach it by itself: notifications go on, at the latest after Winnow was opened on that device once.
- I block notifications in the browser and not in Winnow: the settings show that they are blocked, and not that they are on.
- Winnow is put back from a backup: devices from before go on, or the settings show that they are off and they can be turned on again.
- A gist is ready twice within moments, or Winnow restarts while it works on one: there is one notification for it, not two. If Winnow is stopped at the
  very moment a gist is ready, its notification may be missing.
- A video is opened on YouTube from the message: it is not marked as watched, because Winnow cannot be told. The owner can mark it later.
- Winnow is out of reach, and another machine has its address in the network that the device is in: this counts as out of reach, and nothing is sent to it.
- A computer on which the browser is not running: the notification comes when it is started, if that is within a day.
- A video is shared from the phone while Winnow is out of reach: as before, the phone's own message says so, and nothing is kept (008 FR-010).

## Requirements *(mandatory)*

### Functional Requirements

**What is told, and when**

- **FR-001**: When a gist is ready, and when Winnow has given up on a video, every device on which notifications are on MUST be told, whether Winnow is
  open there or not. This MUST cover new videos, those tried again and reprocessed ones, wherever they were added from. A new suggestion alone, a rating
  and the check "Does it help?" MUST NOT cause one.
- **FR-002**: A failure after which Winnow tries again by itself MUST NOT cause one.
- **FR-003**: A notification MUST show the title of the video, or its link when the title is not known, whether its gist is ready, there is none, or it
  could not be made again, and the suggestion of FR-003a. A title longer than 200 characters MAY be shortened. Besides that it MUST carry only which video
  it is, in Winnow and on YouTube. Nothing else of the gist, the library or the owner MUST be in it: no reason of a suggestion, no verdict or words of the
  owner, no text, no tags, no reason of a failure.
- **FR-003a**: When a gist is ready, its notification MUST show the suggested verdict, as a suggestion and in words (001 FR-012b), with the mark of a
  close call where there is one (003 FR-015a). It MUST leave it out when there is no suggestion, and when the owner has rated the gist.
- **FR-004**: There MUST be at most one for each time that a video is done, and one video's MUST NOT take the place of another's. When
  Winnow cannot know whether one has arrived, it MUST NOT send it again.
- **FR-005**: A device on which Winnow is in view and shows this result MUST NOT show one: the library with this video in its list, or the video's page. A
  gist that was made again shows only on its page, because the library looks the same as before. Another gist, the settings, the message of FR-017, or a
  page that has lost its connection to Winnow do not show it. When Winnow cannot be sure, it MUST tell the device. In Safari, and on an iPhone or iPad, it
  MUST come all the same, because Safari takes the permission away from a website that gets something and shows nothing.
- **FR-006**: Pressing a notification MUST open that video's page, in a window of Winnow that is open already where there is one, and after the sign-in
  when one is needed. Words that are not saved there MUST be asked about before they are left.
- **FR-007**: A notification that could not be delivered MUST be given up after one day.

**Turning on and off**

- **FR-008**: Notifications MUST be off until the owner turns them on, for each device. Winnow MUST NOT ask for the browser's permission or mention
  notifications outside of the settings.
- **FR-009**: The settings MUST have them as a section of the group System, as a preference of a device
  ([how the settings grow](../010-settings-redesign/contracts/settings.md)). Before they are turned on, the section MUST say what one gets and through
  whom it goes.
- **FR-010**: The section MUST show how things really are on this device: on, off, blocked by the browser, or not possible and what is missing for it.
  When it cannot find out, it MUST say that, and not "off". When turning something off fails, it MUST say that too.
- **FR-011**: Turning them on MUST send a first notification the same way as all later ones. If that cannot be sent, they MUST stay off, and the section
  MUST say why.
- **FR-012**: The section MUST say for how many other devices they are on, and MUST be able to turn off all of those at once.
- **FR-013**: Signing out on a device MUST turn them off there, and only once the owner really leaves. The end of a session by its age MUST NOT.
- **FR-014**: A device that the push service reports as gone MUST be forgotten without the owner's doing.

- **FR-014a**: A later notification that could not be sent MUST be noted in the server's log, with the time and the reason, and without anything that it
  carried or that is needed to reach the device (FR-023). Winnow itself MUST NOT show it, in the settings or elsewhere.

**Out of reach**

- **FR-015**: Turning notifications on and getting them MUST work when Winnow cannot be reached from the internet, as long as Winnow can reach the push
  service, and the device can reach Winnow while they are turned on.
- **FR-016**: A notification MUST be complete by itself: a device MUST NOT need to reach Winnow to show it.
- **FR-017**: When a pressed notification cannot open Winnow, the owner MUST see within 5 seconds that it is out of reach, what the notification said, that
  it may take the network or the VPN that Winnow is in, a way to try again that leads to the same gist, and a link to the video on YouTube. For the
  link the notification carries which video it is on YouTube (FR-003), and nothing more. Winnow MUST NOT try again by itself.
- **FR-018**: FR-017 MUST NOT change anything else about how Winnow is opened, loaded or shared to, and nothing of the library MUST be kept on the
  device for it beyond what the notification carries.

**Privacy and protection**

- **FR-019**: What a notification carries MUST be encrypted so that only the device it is for can read it (constitution, Principle VI).
- **FR-020**: Nothing MUST be sent to a push service while notifications are on for no device, except the first notification to a device that is being
  turned on (FR-011). Winnow MUST NOT send it the owner's name or email address, or the address of Winnow. What a browser tells its own maker when
  notifications are turned on is not in Winnow's hands. With Chrome that is the address of Winnow, and the documentation says so (FR-026).
- **FR-021**: Winnow MUST send notifications only to the push services of browsers, so that nobody can use this to make it call other addresses, above
  all in the network that it is in.
- **FR-022**: Turning notifications on or off MUST need exactly the session that the rest of Winnow needs, and no other website MUST be able to do it.
- **FR-023**: What is needed to reach a device MUST be handled as a secret: never in a log, a page, an answer of the API or the export. The key with
  which Winnow identifies itself to push services MUST come from a secret file when the deployer provides one, and otherwise be made by Winnow and kept
  with its data, as the session key is.

**Everything else**

- **FR-024**: Making a gist MUST NOT wait for a notification, and MUST NOT fail because of one.
- **FR-025**: It MUST work without any configuration by the deployer, beyond an address with https and a way out to the push services.
- **FR-026**: The documentation MUST say what a deployment needs, including how a Winnow in a private network gets a certificate that devices trust;
  which addresses Winnow calls for it; and what the push service learns: when, how often and how large, the public address that Winnow's calls come
  from, and what the browser itself tells its maker.
- **FR-027**: Everything that the settings use for this MUST be part of the documented HTTP API.
- **FR-028**: Everything new MUST be usable with the keyboard and a screen reader, on a phone, and in light and dark, by WCAG 2.2, level AA (004 FR-032).
- **FR-029**: The default tests MUST NOT call a real push service.

### Key Entities

- **Notified device**: one browser for which the owner turned notifications on. What Winnow needs to reach and encrypt for it, and since when. It
  belongs to the copy of Winnow, like everything else, and holds nothing about the videos.
- **Notification**: which video, its title, whether its gist is ready, there is none or it could not be made again, and the suggested verdict. It is
  sent and not stored.
- **Winnow's key for push services**: shows a push service that notifications for a device come from the same Winnow that the device agreed to.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: With a device that is on the internet, 19 of 20 notifications arrive within 10 seconds after the gist is ready, with Winnow closed.
- **SC-002**: From the open settings, turning them on takes at most 3 presses, the browser's own question included, and the first notification is there
  within 10 seconds.
- **SC-003**: With a Winnow that cannot be reached from the internet, and the device outside of its network, SC-001 holds as well.
- **SC-004**: In 20 of 20 tries with Winnow out of reach, pressing a notification shows the message of FR-017 within 5 seconds. Once Winnow is in reach,
  one press opens the gist.
- **SC-005**: In everything that Winnow sends to a push service during a trial, no title, link, verdict, name or address of Winnow can be read.
- **SC-006**: With notifications on for no device, and none being turned on, a trial shows no call to a push service.
- **SC-007**: Sharing a video from the phone takes as long as before: of five shares, the one in the middle takes at most half a second longer.

## Assumptions

**Decided without asking, and easy to change now**

- **Failures are told too.** Otherwise a notification that does not come could mean that it still works, or that it never will.
- **Reprocessing is told too.** It takes as long as a new gist, and the owner has asked for it.
- **A rated gist gets no suggestion in its notification.** What the owner said is what they see everywhere else, and sending that as well would put more
  of them into a notification than the amendment allows.
- **The reason of a suggestion stays out.** It is a sentence about the video and the owner's taste. The gist has it.
- **All or nothing for each device.** No choice of which videos, no quiet hours: phones and computers have those themselves.
- **A number and one button for the other devices**, not a list with names. The owner has few, and turning them on again takes two presses.
- **A day** is how long an undelivered notification is kept. After that the library says it better.

**From the inputs**

- Notifications need an address with https that the device trusts. Browsers allow them nowhere else, and Winnow cannot change that. What the settings
  look like without it is the next spec. Until then the section says what is missing (FR-010), as the one for the Android phone does.
- On an iPhone or iPad it works only after Winnow was added to the Home Screen. The settings say so. Android and computers come first: whether all of this
  holds on an iPhone has to be tried by somebody who has one.
- A computer shows notifications while the browser runs, if only in the background.
- Whether what a notification says may show on a locked screen is a setting of the phone.
- Winnow reaches the internet already, for captions and for the model.
- If a VPN takes all traffic of a device, its network has to let the device reach the push service.
- One owner and one copy, as in every spec before. Whoever is let in can turn on notifications for their device, and is told about every video.

**To be tried on a real phone before the rest is built**

- That a notification arrives on an Android phone outside of the network of its Winnow, and that one turned on inside keeps working there.
- That the message of FR-017 comes in time. An address in a private network often does not refuse but stays silent, so a browser may wait much longer by
  itself.
- That sharing from the YouTube app is not slowed down. Today Chrome finds a background script that does nothing, for exactly this reason
  ([008, research R4](../008-add-from-youtube/research.md#r4-an-empty-background-script)). This feature gives it something to do.
- Whether a certificate from the owner's own authority is enough on a phone, or only a public one.

**What this changes in earlier specs** (to be noted there when it is built)

- 008, research R4 (an empty background script), by FR-006 and FR-017. Its FR-010 stays: a shared video is not kept.
- 008 FR-030 (installation is offered only on Android): on an iPhone or iPad the settings now say how to add Winnow to the Home Screen, because
  notifications need it there, and Winnow describes itself as an app there too. It is still never offered by itself, and not on a computer.
- 010, `contracts/settings.md`: a preference of a device of which Winnow has to know too, because it does the sending.
