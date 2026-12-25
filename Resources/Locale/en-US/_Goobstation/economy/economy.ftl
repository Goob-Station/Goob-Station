bank-account-number = Account #{$number}
bank-balance-markup = [font size=14]Balance: [color=#e8c45a]{$balance} spesos[/color][/font]
bank-history-entry-credit = [color=#7a7a7a]{$time}[/color] [color=#6fd16f]+{$amount}[/color] {$description}
bank-history-entry-debit = [color=#7a7a7a]{$time}[/color] [color=#e05a5a]-{$amount}[/color] {$description}

bank-transaction-opening = Opening balance
bank-transaction-payroll = Payroll
bank-transaction-bonus = Bonus
bank-transaction-bonus-reason = Bonus: {$reason}
bank-transaction-atm-deposit = ATM deposit
bank-transaction-atm-withdraw = ATM withdrawal
bank-transaction-cargo-order = Cargo order: {$product}
bank-transaction-cargo-refund = Refund, cargo order cancelled: {$product}
bank-transaction-cargo-partial-refund = Partial refund, cargo order: {$product}

bank-program-name = NanoBank
bank-program-no-account = No bank account is linked to the inserted ID.
bank-program-last-paycheck = Last paycheck: {$amount} spesos
bank-program-next-payday = Next payday in {$minutes} {$minutes ->
    [one] minute
   *[other] minutes
}
bank-program-history-header = Recent transactions

atm-window-title = ATM
atm-window-no-account = Wear or hold an ID card with a linked bank account.
atm-window-amount = Amount to withdraw
atm-window-withdraw = Withdraw
atm-window-deposit-hint = Use spesos on the ATM to deposit them.
atm-no-account = The ATM can't find a bank account linked to your ID.
atm-deposited = Deposited {$amount} spesos. Balance: {$balance}.

payroll-notification-header = Payday
payroll-notification-body = You were paid {$amount} spesos. Balance: {$balance}.
payroll-bonus-notification-header = Bonus received
payroll-announcement-sender = Payroll Office
payroll-shortfall-announcement = The station treasury could not cover this payroll cycle. Crew were paid {$percent}% of their wages.

payroll-console-title = Payroll
payroll-console-card-slot = Card to link
payroll-console-treasury = Treasury: [color=#e8c45a]{$amount}[/color]
payroll-console-reserve = Payroll reserve: [color=#e8c45a]{$amount}[/color]
payroll-console-next-payday = Next payday: {$minutes}m {$seconds}s
payroll-console-card-header = Card slot
payroll-console-card-none = [color=#7a7a7a]Insert an ID card to link it to an account.[/color]
payroll-console-card-linked = {$name}, linked to account #{$number}
payroll-console-card-unlinked = {$name}, [color=#e05a5a]no linked account[/color]
payroll-console-department-info = {$count}/{$total} paid, {$cost} per payday
payroll-console-department-info-unassigned = {$total} {$total ->
    [one] account
   *[other] accounts
}, no payroll department
payroll-console-unassigned = Unassigned
payroll-console-wage = Base wage
payroll-console-set = Set
payroll-console-search = Search by name, job or account number
payroll-console-payable-only = Paid only
payroll-console-percent = {$value}%
payroll-console-employee-pay-short = {$amount} next
payroll-console-employee-pay = Next paycheck: {$projected} · Last: {$last}
payroll-console-no-selection = [color=#7a7a7a]Select a crew member to adjust their pay, issue a bonus or link a card.[/color]
payroll-console-detail-name = [font size=14][bold]{$name}[/bold][/font]
payroll-console-status-payable = [color=#6fd16f]On payroll[/color]
payroll-console-status-unpaid = [color=#e05a5a]Not paid[/color] [color=#7a7a7a](dead, disconnected, or no payroll department)[/color]
payroll-console-multiplier = Pay multiplier
payroll-console-bonus-header = Bonus
payroll-console-bonus = Pay bonus
payroll-console-bonus-amount = Bonus amount
payroll-console-bonus-reason = Bonus reason
payroll-console-link = Link inserted card
payroll-console-unlink = Unlink card
payroll-console-link-taken = That ID is already linked to another account. Unlink that account first.
payroll-console-detail-card-linked = Card: [color=#6fd16f]linked[/color]
payroll-console-detail-card-none = Card: [color=#e05a5a]none, account locked[/color]
payroll-console-multiplier-self = You can't change your own pay.
payroll-console-access-denied = Access denied.
payroll-console-bonus-self = You can't pay yourself a bonus.
payroll-console-bonus-failed = The treasury can't cover that bonus without dipping into the payroll reserve.

personal-order-no-account = You need an ID card with a linked bank account to place orders here.
personal-order-insufficient-funds = Insufficient funds: this order costs {$cost} spesos, you have {$balance}.
personal-order-refund-header = Cargo refund
personal-order-console-account = [bold]{$name}[/bold] [font="Monospace"]\[#{$number}\][/font]
personal-order-console-no-account = [color=#e05a5a]No linked bank account[/color]

cargo-console-menu-points-amount-reserved = ${$amount} [color=#7a7a7a](${$reserved} reserved for payroll)[/color]
cargo-console-menu-order-row-prepaid = {$title} (prepaid)

cargo-console-order-menu-prepay-button = Prepay

bank-transaction-vending = Vending: {$item}
cash-credit-inserted = Inserted {$amount} spesos. Credit: {$credit}.
economy-payment-no-account = That costs {$price} spesos. Insert cash or carry an ID with a linked bank account.
economy-payment-insufficient = That costs {$price} spesos, but your account only has {$balance}.

vending-machine-keypad-price = PRICE
vending-machine-keypad-credit = CREDIT
vending-machine-keypad-coin-return = RETURN
vending-machine-keypad-price-tag = ${$price}
vending-machine-keypad-free = FREE

bank-transaction-materials = Materials: {$amount}x {$material}
global-silo-title = Station Material Silo
global-silo-material = Material
global-silo-price-header = Price per sheet
global-silo-empty = The silo is empty.
global-silo-set = Set
global-silo-price-denied = Only the Quartermaster can change material prices.
global-silo-eject-header = Eject sheets
global-silo-eject = x{$sheets}
global-silo-eject-denied = You need cargo access to eject materials.
material-dispenser-title = Material Dispenser
material-dispenser-unlinked = No station material silo found.
material-dispenser-empty = The station silo is empty.
material-dispenser-stock = {$sheets} in stock
material-dispenser-price = {$price} each
material-dispenser-buy = {$amount}
material-dispenser-credit = Cash: [color=#e8c45a]{$credit}[/color]
material-dispenser-return-cash = Return cash
material-dispenser-out-of-stock = The silo doesn't have that much.

bank-transaction-recycling = Recycling
trash-recycler-title = Recycling Machine
trash-recycler-credit = Credit: [color=#e8c45a]{$credit}[/color]
trash-recycler-rate = {$pay} spesos per item
trash-recycler-deposit = Deposit to ID
trash-recycler-cash = Dispense cash

payment-terminal-title = Payment Terminal
payment-terminal-link = Link my ID
payment-terminal-unlink = Unlink
payment-terminal-owner = Paying into: [bold]{$name}[/bold] [color=#7a7a7a]#{$number}[/color]
payment-terminal-unlinked = [color=#e05a5a]Not linked to an account[/color]
payment-terminal-pending = Charging [color=#e8c45a]{$amount} spesos[/color] {$memo}
payment-terminal-idle = [color=#7a7a7a]No charge set.[/color]
payment-terminal-amount = Amount
payment-terminal-memo = What for?
payment-terminal-charge = Charge
payment-terminal-cancel = Cancel
payment-terminal-no-account = No linked bank account found.
payment-terminal-self = You can't pay yourself.
payment-terminal-insufficient = Declined: {$amount} spesos needed, account has {$balance}.
payment-terminal-not-enough-cash = That's not enough cash. It costs {$amount} spesos.
payment-terminal-paid = Paid {$amount} spesos.
payment-terminal-cash = cash
payment-terminal-transaction-out = Payment to {$name}
payment-terminal-transaction-in = Payment from {$name}
payment-terminal-transaction-cash = Cash payment
payment-terminal-notification-header = Payment received
payment-terminal-notification-body = {$name} paid you {$amount} spesos.
payment-terminal-examine-idle = It's set up to pay [bold]{$owner}[/bold].
payment-terminal-examine-pending = It's requesting [color=#e8c45a]{$amount} spesos[/color] for [bold]{$owner}[/bold]. {$memo}

personal-order-cancel-denied = Only the person who paid for this order can cancel it.

nano-chat-money-tooltip = Send money
nano-chat-money-placeholder = Amount to send
nano-chat-money-content = Sent you {$amount} spesos
nano-chat-money-sent = Sent [color=#e8c45a]{$amount} spesos[/color]
    {$status}
nano-chat-money-received = Received [color=#e8c45a]{$amount} spesos[/color]
    {$status}
nano-chat-money-status-none = [color=#e05a5a]Not delivered[/color]
nano-chat-money-status-pending = [color=#7a7a7a]Waiting to be accepted[/color]
nano-chat-money-status-accepted = [color=#6fd16f]Accepted[/color]
nano-chat-money-status-declined = [color=#e05a5a]Declined[/color]
nano-chat-money-status-cancelled = [color=#7a7a7a]Cancelled[/color]
nano-chat-money-accept = Accept
nano-chat-money-decline = Decline
nano-chat-money-cancel = Cancel
nano-chat-money-no-account = No bank account is linked to this ID.
nano-chat-money-insufficient = You don't have {$amount} spesos. Balance: {$balance}.
bank-transaction-nanochat-out = NanoChat transfer to #{$number}
bank-transaction-nanochat-in = NanoChat transfer from {$name}
bank-transaction-nanochat-refund = NanoChat transfer returned
