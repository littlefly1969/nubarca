#!/usr/bin/env python3
"""A SKIPPED RACE IS NOT A PASSED ONE.

The concurrency tests in the merge gate (Album Share, and the party guest
book's races against the game and the end of the party) run against real
PostgreSQL through
Testcontainers, and the fixture answers `Skip.IfNot(Available)` when Docker is
missing so that a developer's laptop does not fail the whole suite. On CI that
kindness becomes a hole: a runner without a working container leaves every race
skipped, `dotnet test` exits 0, and the job goes green having verified nothing —
while the invariants those tests exist to gate are the ones this feature's
correctness rests on.

So the gate asserts the outcome rather than the exit code: every named race must
be present in the results, and every one of them must have PASSED. A rename that
drops one silently is caught here too, which is why the list is written out
instead of being counted.
"""

from __future__ import annotations

import sys
import xml.etree.ElementTree as ET
from pathlib import Path

# The races, by name. Written out rather than counted so that deleting or
# renaming one is a failure of this gate and not a quiet reduction of it.
REQUIRED = {
    "Two_creates_at_the_same_instant_leave_one_live_link",
    "A_rotation_racing_a_removal_never_carries_the_removed_address_forward",
    "Two_resends_produce_one_challenge_and_one_usable_code",
    "Fifty_one_addresses_arriving_together_do_not_exceed_the_ceiling",
    "A_reactivation_racing_a_new_address_for_the_last_slot_respects_the_ceiling",
    # The party guest book on the television: the game and the book never
    # share the screen, and an ended party never keeps the book on it.
    "A_guest_book_that_commits_first_turns_the_next_challenge_away",
    "A_challenge_that_commits_first_turns_the_guest_book_away",
    "A_game_win_returns_to_intermission_before_the_next_race",
    "Released_together_again_and_again_there_is_always_exactly_one_winner",
    "A_show_on_tv_that_wins_the_row_is_cleared_by_the_end_of_the_party",
    "A_show_on_tv_that_arrives_after_the_end_is_claimed_is_refused_as_not_live",
    "Released_together_again_and_again_an_ended_party_never_keeps_the_book_on_the_tv",
    # An owner's direct print: one key is one sheet, a loan's last sheet is taken once.
    "One_Key_Sent_Six_Times_At_Once_Is_One_Sheet",
    "The_Last_Sheet_Of_A_Loan_Is_Taken_Once",
    "One_Key_Racing_For_The_Last_Sheet_Spends_It_Once",
    # RemoveSystemRagIndex drops the system RAG tables: Up, Down and the
    # leftover tag jobs must actually run against PostgreSQL.
    "Drops_The_System_Index_And_Keeps_The_Document_Tables",
    "Rolls_Back_To_Empty_Tables_And_Forward_Again",
    "Closes_Leftover_Tag_Jobs_And_Leaves_Every_Other_Job_Alone",
    # Subalbums: every write of an album is serialized on its row, and the
    # database keeps one case-folded name and memberships inside their album.
    "Two_Creates_Differing_Only_In_Case_Leave_One_Subalbum",
    "Creates_Racing_For_The_Last_Place_Respect_The_Limit",
    "A_Move_Racing_A_Delete_Never_Fails_And_Never_Points_At_Nothing",
    "The_Products_Subalbum_Racing_A_Hosts_Of_The_Same_Name_Never_Fails",
    "The_Database_Refuses_A_Membership_In_Another_Albums_Subalbum",
    "An_Album_With_Subalbums_Is_Deleted_The_Way_The_Previous_Release_Deletes_It",
    "Upgrades_A_Library_And_Keeps_Every_Delete_Path_Of_The_Previous_Release",
    # Media sent before the party: the budget is decided at the point of
    # acceptance, inside the upload's transaction.
    "Two_Requests_Of_One_Guest_Racing_For_The_Last_Slot_Spend_It_Once",
    "A_Budget_Lowered_During_A_Batch_Stops_It_At_That_Moment",
    "A_Host_Change_Waits_For_The_File_Being_Admitted",
    "A_Party_Starting_Waits_For_The_File_Being_Admitted_And_Then_Closes_The_Door",
    "A_Link_Revoked_During_A_Batch_Takes_Nothing_More",
    "A_Failure_Or_A_Cancellation_Between_Claim_And_Commit_Consumes_Nothing",
    "The_Party_Wide_Guard_Holds_However_Many_Browsers_Arrive",
}

NS = {"t": "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"}


def outcomes(results_dir: Path) -> dict[str, str]:
    """Every test name in the trx files, mapped to its outcome."""
    found: dict[str, str] = {}
    for trx in results_dir.rglob("*.trx"):
        for result in ET.parse(trx).getroot().iter(f"{{{NS['t']}}}UnitTestResult"):
            name = result.get("testName") or ""
            # The trx carries the method name, sometimes with a class prefix.
            short = name.rsplit(".", 1)[-1].split("(", 1)[0]
            found[short] = result.get("outcome") or "Unknown"
    return found


def main() -> int:
    if len(sys.argv) != 2:
        print("usage: assert-concurrency-gate.py <results-directory>", file=sys.stderr)
        return 2

    results_dir = Path(sys.argv[1])
    if not results_dir.exists():
        print(f"FAIL: no results at {results_dir}", file=sys.stderr)
        return 1

    found = outcomes(results_dir)
    problems: list[str] = []

    for name in sorted(REQUIRED):
        outcome = found.get(name)
        if outcome is None:
            problems.append(f"  {name}: NOT FOUND in the results")
        elif outcome != "Passed":
            # `NotExecuted` is what a Skip produces, and it is the case this
            # script exists for: Docker was unavailable and the race never ran.
            hint = " (skipped — was Docker available?)" if outcome == "NotExecuted" else ""
            problems.append(f"  {name}: {outcome}{hint}")

    if problems:
        print(
            "FAIL: the concurrency gate did not run clean.\n"
            + "\n".join(problems),
            file=sys.stderr,
        )
        return 1

    print(f"Concurrency gate: {len(REQUIRED)} races ran and passed.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
