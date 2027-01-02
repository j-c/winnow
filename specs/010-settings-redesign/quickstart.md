# Quickstart: Settings That Are Easy to Find and Easy to Grow

## 1. Try it

```bash
scripts/build-ui.sh --install
dotnet run --project src/Winnow.Web   # with the settings of docs/configuration.md
```

- On a phone, or a window narrower than 768 px: press the gear. The list of groups comes, with the version at its end. Open each group, go back with
  "All settings" and with Back.
- On a wider window: the gear opens "System" under the tabs System, Ratings and Integrations. Move between them with a press and with Tab and
  Enter: the page does not move sideways.
- In "Ratings", correct one far down, and come back to the same place.
- Open `/settings/nothing`: there is no such page.

## 2. Which test proves which scenario

| Scenario | Test |
|---|---|
| US1 S1, S2 | `Settings/US1_GroupsTests.US1_S1_S2_On_a_phone_the_settings_start_with_the_groups_and_each_opens_as_its_own_page` |
| US1 S3, S4 | `Settings/US1_GroupsTests.US1_S3_S4_On_a_larger_screen_the_groups_are_tabs_above_the_first_and_one_press_moves_between_them`, `Interface/US6_ScreenReaderTests.US6_S2_In_the_tabs_of_the_settings_the_focus_stays_and_the_heading_is_said` |
| US1 S5 | `Settings/US1_GroupsTests.US1_S5_A_group_opens_again_after_reloading_and_in_a_new_tab`, `Winnow.Web.Tests/ShellTests.Every_address_answers_with_the_page_of_the_interface` |
| US1 S6 | `Settings/US1_GroupsTests.US1_S6_An_address_of_no_group_is_no_page` |
| US1 S7 | `Settings/US1_GroupsTests.US1_S7_Going_to_another_group_asks_about_words_that_are_not_saved`, `Interface/US3_WordsTests.US3_S3_Leaving_asks_and_staying_changes_nothing` ("another group") |
| US2 S1 | `Interface/US5_TasteTests.US5_S1_The_system_has_the_description_the_check_and_the_export` |
| US2 S2 | `Interface/US5_TasteTests.US5_S5_Forgetting_all_ratings_says_how_many_and_asks`, `Interface/EveryStateTest` ("the page of the ratings without any") |
| US2 S3 | `Interface/US5_TasteTests.FR006_The_ratings_are_a_group_of_the_settings_of_their_own`, `Interface/US5_TasteTests.US5_S4_Older_ratings_follow_and_each_leads_to_its_gist_or_video_and_to_its_correction` |
| US2 S4 | `Interface/US5_TasteTests.US5_S4_Older_ratings_follow_and_each_leads_to_its_gist_or_video_and_to_its_correction` |
| US2 S5 | `Interface/US5_TasteTests.US5_S4_The_rating_of_a_deleted_gist_is_removed_after_a_question` |
| US3 S1, S2 | `ui/tests/settings.test.ts` |
| Edge: a window that grows or shrinks | `Settings/US1_GroupsTests.A_phone_window_that_grows_opens_the_first_group_under_the_tabs_and_one_that_shrinks_keeps_its_group` |
| FR-011 | `Settings/US1_GroupsTests.The_tabs_and_the_page_stay_where_they_are_from_a_short_group_to_a_long_one` |
| The old address of the ratings | `Settings/US1_GroupsTests.The_old_address_of_the_ratings_opens_them_in_the_settings` |
| FR-005 | `Interface/VersionTests` |
| Every page and state, accessibility | `Interface/US6_AccessibilityTests.No_page_and_no_state_breaks_a_rule`, `Interface/US6_KeyboardTests.US6_S1_Tab_comes_to_every_control_in_the_order_of_reading`, `Interface/US6_ScreenReaderTests.US6_S6_Zoomed_to_400_percent_a_laptop_gets_the_phone_layout_and_everything_can_be_read` |
