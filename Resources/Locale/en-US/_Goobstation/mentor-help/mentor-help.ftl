ui-options-function-open-mentor-help = Open mentor help
mentor-help-lobby-button = Mentor Help

mentor-help-title = Mentor Help
mentor-help-ask = Ask for help
mentor-help-no-tickets = No open tickets
mentor-help-accept = Accept
mentor-help-release = Hand back
mentor-help-release-tooltip = Return this ticket to the queue for another mentor.
mentor-help-end = End ticket
mentor-help-project = Appear
mentor-help-return = Return
mentor-help-hologram = Hologram: {$name}
mentor-help-hologram-tooltip = Choose what you look like when you appear.
mentor-help-placeholder = Type a message...

mentor-help-status-new = Stuck on something? Describe it here and a mentor will pick it up. To report a player, use admin help.
mentor-help-status-none = Pick a ticket to read it.
mentor-help-status-waiting = Waiting for a mentor.
mentor-help-status-open = [bold]{$player}[/bold] is waiting for a mentor.
mentor-help-status-helped = [bold]{$mentor}[/bold] is helping you.
mentor-help-status-claimed = [bold]{$mentor}[/bold] is helping [bold]{$player}[/bold].
mentor-help-status-closed = [bold]{$player}[/bold]'s ticket is closed.
mentor-help-status-closed-own = This ticket is closed. Send a message to open a new one.

mentor-help-row-open = {$player} ({ $minutes ->
    [0] new
    *[other] {$minutes}m
})
mentor-help-row-mine = {$player} (yours)
mentor-help-row-claimed = {$player} ({$mentor})
mentor-help-row-closed = {$player} (closed)

mentor-help-line-player = [bold]{$sender}[/bold]: {$text}
mentor-help-line-mentor = [color=#3fa9ff][bold]{$sender}[/bold][/color]: {$text}
mentor-help-line-system = [color=gray][italic]{$text}[/italic][/color]

mentor-help-chat-message = \[Mentor\] [BubbleHeader][bold][Name]{$name}[/Name][/bold][/BubbleHeader]: [BubbleContent]{$message}[/BubbleContent]
mentor-help-chat-system = \[Mentor\] [italic]{$message}[/italic]

mentor-help-ping-opened = New ticket from {$player}: {$message}
mentor-help-ping-released = {$player} needs another mentor.

mentor-help-accepted = {$mentor} accepted the ticket.
mentor-help-released = {$mentor} handed the ticket back. Waiting for another mentor.
mentor-help-closed = {$name} closed the ticket.
mentor-help-closed-disconnected = The ticket closed because the player left.
mentor-help-player-left = {$player} disconnected.
mentor-help-nobody-online = No mentors are online right now. Your ticket will stay open until one joins.
mentor-help-rate-limited = You're sending mentor help messages too quickly.
mentor-help-accept-own = You can't accept your own ticket.
mentor-help-accept-taken = {$mentor} already accepted that ticket.

mentor-hologram-fail-already = You're already appearing to someone.
mentor-hologram-fail-player = They aren't in the round right now.
mentor-hologram-fail-lobby = Join the round or observe before appearing to someone.
mentor-hologram-fail-visiting = Return to your own body first.

mentor-hologram-return-manual = You return to yourself.
mentor-hologram-return-body = Something is happening to your body!
mentor-hologram-return-player-gone = The player you were helping is gone.
mentor-hologram-return-released = You handed the ticket back.
mentor-hologram-return-closed = The ticket was closed.
mentor-hologram-return-detached = You left your hologram.

cmd-mentor-player-not-found = Unable to find player {$player}.
cmd-mentor-hint-player = [player]
cmd-mentoradd-desc = Gives a player the mentor role.
cmd-mentoradd-help = Usage: {$command} <username>
cmd-mentoradd-added = {$player} is now a mentor.
cmd-mentoradd-already = {$player} is already a mentor.
cmd-mentorremove-desc = Removes a player's mentor role.
cmd-mentorremove-help = Usage: {$command} <username>
cmd-mentorremove-removed = {$player} is no longer a mentor.
cmd-mentorremove-not-mentor = {$player} isn't a mentor.
cmd-mentorlist-desc = Lists every player with the mentor role.
cmd-mentorlist-help = Usage: {$command}
cmd-mentorlist-none = There are no mentors.
cmd-mentorlist-online = {$player} (online)
cmd-mentorlist-offline = {$player}
cmd-mentorsay-desc = Sends a message to your mentor ticket.
cmd-mentorsay-help = Usage: {$command} <message>
cmd-openmentorhelp-desc = Opens the mentor help window.
cmd-openmentorhelp-help = Usage: {$command}
