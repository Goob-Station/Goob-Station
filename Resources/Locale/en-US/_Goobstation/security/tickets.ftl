ticket-crime-disturbance = Disturbance
ticket-crime-petty-theft = Petty Theft
ticket-crime-illegal-substances = Possession/Use of Illegal Substances
ticket-crime-trespass = Trespass
ticket-crime-vandalism = Vandalism
ticket-crime-animal-cruelty = Animal Cruelty
ticket-crime-property-damage = Damage/Destruction of Property
ticket-crime-endangerment = Endangerment
ticket-crime-failure-to-comply = Failure to Comply
ticket-crime-restricted-gear = Possession of Restricted Gear
ticket-crime-rioting = Rioting

ticket-item-name = ticket #{$number}
ticket-paper-content = [head=2]SECURITY CITATION #{$number}[/head]
    Issued to: {$name}
    Offense: {$crime} ({$code})
    Fine: {$fine} spesos
    Issued by: {$issuer}
    Pay this fine at the ticket console in the security lobby within {$minutes} minutes. Failure to pay is a crime and will result in an arrest warrant.

ticket-printer-title = Ticket Printer
ticket-printer-targets = Nearby
ticket-printer-crimes = Offense
ticket-printer-refresh = Refresh
ticket-printer-issue = Print ticket
ticket-printer-crime-entry = {$code} {$name} ({$fine})
ticket-printer-select = [color=#7a7a7a]Select a person and an offense.[/color]
ticket-printer-summary = {$name}: {$crime}, [color=#e8c45a]{$fine} spesos[/color]
ticket-printer-out-of-range = They're too far away.

ticket-history-issued = Ticket #{$number}: {$crime} ({$fine} spesos)
ticket-history-paid = Paid ticket #{$number}
ticket-history-overdue = Failure to Pay Ticket (ticket #{$number})
ticket-wanted-reason = {$crime}, Failure to Pay Ticket (ticket #{$number})
ticket-system-initiator = Ticket system
ticket-overdue-announcement = {$name} failed to pay ticket #{$number} and is now wanted.

ticket-console-title = Ticket Console
ticket-console-tab-pay = Pay
ticket-console-tab-active = Active
ticket-console-tab-fines = Fines
ticket-console-ticket-slot = Ticket
ticket-console-id-slot = ID card
ticket-console-inserted-header = Ticket
ticket-console-no-ticket = [color=#7a7a7a]Insert a ticket.[/color]
ticket-console-ticket-info = [bold]#{$number}[/bold] {$name}
    {$crime}, [color=#e8c45a]{$fine} spesos[/color]
    {$status}
ticket-status-active = [color=#e8c45a]Unpaid[/color]
ticket-status-paid = [color=#6fd16f]Paid[/color]
ticket-status-overdue = [color=#e05a5a]Overdue[/color]
ticket-status-cancelled = [color=#7a7a7a]Cancelled[/color]
ticket-console-payment-header = Payment
ticket-console-card = Card: {$name}
ticket-console-no-card = [color=#7a7a7a]No card inserted. Your own ID will be charged.[/color]
ticket-console-credit = Cash: [color=#e8c45a]{$credit}[/color]
ticket-console-return-cash = Return cash
ticket-console-pay = Pay fine
ticket-console-no-active = No unpaid tickets.
ticket-console-remaining = {$minutes}:{$seconds ->
    [0] 00
    [1] 01
    [2] 02
    [3] 03
    [4] 04
    [5] 05
    [6] 06
    [7] 07
    [8] 08
    [9] 09
   *[other] {$seconds}
}
ticket-console-fine-amount = {$fine}
ticket-console-set = Set
ticket-console-paid = Ticket #{$number} paid.
ticket-console-not-payable = That ticket can no longer be paid.
ticket-console-command-denied = Only the Head of Security or Warden can do that.
ticket-console-cancel = Cancel
ticket-history-cancelled = Ticket #{$number} cancelled
ticket-issued-announcement = Ticket #{$number} issued to {$name} for {$crime} ({$fine} spesos) by {$issuer}.
ticket-cancelled-announcement = Ticket #{$number} for {$name} was cancelled by {$canceller}.

bank-transaction-ticket = Ticket #{$number}
bank-transaction-ticket-share = Ticket #{$number} share
ticket-share-notification-header = Ticket paid
ticket-share-notification-body = Ticket #{$number} was paid. Your share: {$amount} spesos.
