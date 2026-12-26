contractor-difficulty-easy = Easy
contractor-difficulty-medium = Medium
contractor-difficulty-hard = Hard

store-currency-display-contractor-reputation = RP

contractor-reason-1 = Wanted by the Syndicate for sabotaging one of our operations.
contractor-reason-2 = Has exploitable information about experimental Nanotrasen technology.
contractor-reason-3 = Must be interrogated about missing Syndicate documents.
contractor-reason-4 = Nanotrasen will pay a generous ransom for this employee.
contractor-reason-5 = Suspected of working for a rival organization.
contractor-reason-6 = Knows the access codes to a Nanotrasen vault.
contractor-reason-7 = Owes a large sum of money to one of our sponsors.
contractor-reason-8 = Was a witness to a deal that never happened.
contractor-reason-9 = Stole a nuclear authentication disk. A plush one, but it is a matter of principle.
contractor-reason-10 = Insulted a very influential person at a corporate party.
contractor-reason-11 = Knows too much about bars of soap in the main hallway.
contractor-reason-12 = [REDACTED]

contractor-hub-ui-title = Contractor uplink
contractor-hub-ui-connecting = Connecting to the Syndicate network...
contractor-hub-ui-access-denied = Access denied. This terminal is not registered to you.
contractor-hub-ui-no-contracts = No contracts are available right now. They will appear once you are on the station and there is someone to kidnap.
contractor-hub-ui-telecrystals = Telecrystals earned
contractor-hub-ui-reputation = Reputation
contractor-hub-ui-completed = Contracts completed
contractor-hub-ui-completed-count = { $completed } of { $total }
contractor-hub-ui-zone = { $difficulty }: { $zone } ({ $reward } TC)
contractor-hub-ui-chosen-zone = Extraction zone — { $zone }
contractor-hub-ui-accept-confirm = Accept this contract?
contractor-hub-ui-abandon = Abandon contract
contractor-hub-ui-dead-penalty = The reward was reduced because the target was dead when extracted.
contractor-hub-ui-status-available = Available
contractor-hub-ui-status-active = Active
contractor-hub-ui-status-completed = Completed
contractor-hub-ui-status-failed = Failed
contractor-hub-ui-status-unavailable = Unavailable
contractor-hub-ui-flavor-left = We need them alive.
contractor-hub-ui-flavor-right = SyndOS 4.21
contractor-hub-popup-target-lost = Your uplink vibrates: the target of the active contract can no longer be reached.
contractor-hub-popup-target-destroyed = Your uplink vibrates: the target's body was destroyed. The reward for the next target of this contract is reduced.

contractor-hub-ui-claim = Claim
contractor-hub-ui-extract = Call extraction
contractor-hub-ui-extraction-hint = Bring the target to the extraction zone and call for a portal. Both of you have to be there.
contractor-hub-ui-extraction-flare = Signal received. The portal opens in { $time }.
contractor-hub-ui-extraction-portal = The portal is open. It closes in { $time }.
contractor-hub-ui-distance = { $distance } m to the zone, direction: { $direction }
contractor-hub-ui-distance-inside = You are in the extraction zone
contractor-hub-ui-distance-unknown = The extraction zone is out of reach

contractor-extraction-popup-not-held = Hold the uplink in your hand!
contractor-extraction-popup-no-contract = There is no active contract.
contractor-extraction-popup-in-progress = The extraction was already called.
contractor-extraction-popup-evacuation = The station is being evacuated, no more portals can be opened.
contractor-extraction-popup-not-in-zone = You and the target have to be in the extraction zone.
contractor-extraction-popup-no-floor = There is no floor here to put a flare on.
contractor-extraction-popup-calling = You start entering an extraction signal...
contractor-extraction-popup-flare-lit = You light a black and red flare. The portal is about to open.

contractor-extraction-message-portal-opened = Extraction signal received, agent. We have opened a temporary portal at your flare. Put the target into it before it closes.
contractor-extraction-message-portal-lost = We have lost the portal, agent. Ensure the place is safe and call for another extraction.
contractor-extraction-message-expired = The window for extraction has closed and so did the portal, agent. Call for another extraction so we can open a new one.
contractor-extraction-message-evacuation = The station is being evacuated, agent. We are closing the portal.
contractor-extraction-message-completed = Well done, agent. The package "{ $target }" has been received and will be returned to the station shortly. Telecrystals credited: { $reward }.
contractor-extraction-message-completed-dead = The package "{ $target }" has been received, agent, but the target is dead. The reward was reduced. Telecrystals credited: { $reward }.

contractor-jail-message-1 = That portal did something to you...
contractor-jail-message-2 = Your head pounds... It feels like it's going to burst out of your skull!
contractor-jail-message-3 = Your head pounds...
contractor-jail-message-4 = You have been kidnapped and interrogated for valuable information! You will be sent back to the station in a few minutes...
contractor-jail-message-return = After the interrogation your captors sent you back to the station with your belongings. Your whole body aches.

role-subtype-syndicate-contractor = Contractor
contractor-role-briefing = You are a Syndicate contractor. Open the contract uplink, accept a contract, bring the target to the extraction zone and call a portal. Living targets are paid in full, dead ones are worth much less.

contractor-round-end-header = [color=crimson]Contractor.[/color] Contracts completed: { $count }, telecrystals earned: { $reward }.
contractor-round-end-alive = - { $target } ({ $job }): alive, { $reward } TC
contractor-round-end-dead = - { $target } ({ $job }): dead, { $reward } TC

contractor-jail-message-souvenir = Your kidnappers left you a souvenir for your troubles.

contractor-news-author = Nyx Daily
contractor-news-kidnapping-title = Kidnapping on board
contractor-news-kidnapping-content =
    Suspected Syndicate activity was reported in the system. There are rumors of a kidnapping aboard { $station }. Occupation of the victim: { $job }.

    According to a reliable source, a note was found with the initials "{ $initials }" and a scribble saying: "{ $reason }"
contractor-news-resignation-title = NT board resigns
contractor-news-resignation-content =
    Nanotrasen's Asset Management board has resigned today after a series of kidnappings aboard { $station }.

    One former member of the board was heard saying: "I can't do this anymore. How does a single shift on this cursed station manage to cost us ten million in ransoms? Is there no security aboard?!"
