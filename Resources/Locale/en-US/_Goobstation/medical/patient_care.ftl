patient-line-connected = You connect { THE($target) }.
patient-line-lost = The line pops loose!
patient-line-disconnect-verb = Disconnect patient
patient-line-must-lie-down = { CAPITALIZE(THE($target)) } needs to be lying down.
patient-line-needs-breath-mask = { CAPITALIZE(THE($target)) } needs to be wearing a breath mask.

iv-drip-slot-bag = IV bag
iv-drip-stopped = The drip stops.
iv-drip-verb-drip = Set to drip
iv-drip-verb-draw = Set to draw blood
iv-drip-verb-rate = Change speed
iv-drip-set-drip = You set it to drip.
iv-drip-set-draw = You set it to draw blood.
iv-drip-set-rate = You set the speed to { $rate }u a second.
iv-drip-examine-drip = It's set to drip [color=yellow]{ $rate }u[/color] a second.
iv-drip-examine-draw = It's set to draw [color=yellow]{ $rate }u[/color] of blood a second.
iv-drip-examine-bag = The bag holds [color=yellow]{ $volume }u[/color].

vitals-monitor-slot = Vitals monitor
vitals-monitor-reading = The monitor reads [color=yellow]{ $rate } BPM[/color]. { $rhythm }.
vitals-monitor-no-patient = The monitor isn't reading anyone.
vitals-monitor-verb-mute = Mute monitor
vitals-monitor-verb-unmute = Unmute monitor
vitals-monitor-muted = The monitor goes quiet.
vitals-monitor-unmuted = The monitor starts beeping again.

anesthesia-machine-connected = You connect the hose to { THE($target) }'s mask.
anesthesia-machine-verb-dose = Dose: { $dose }
anesthesia-machine-set-dose = You set the dose to { $dose }.
anesthesia-machine-examine = The dose is set to [color=yellow]{ $dose }[/color].
anesthesia-dose-light = light
anesthesia-dose-standard = standard
anesthesia-dose-deep = deep

blood-rejection-self = Your blood burns!
blood-rejection-others = { CAPITALIZE(THE($target)) } shivers and breaks out in hives!

triage-tag-selected-green = Green tag
triage-tag-selected-yellow = Yellow tag
triage-tag-selected-red = Red tag
triage-tag-selected-black = Black tag
triage-tag-applied-green = { CAPITALIZE(THE($target)) } is tagged green.
triage-tag-applied-yellow = { CAPITALIZE(THE($target)) } is tagged yellow.
triage-tag-applied-red = { CAPITALIZE(THE($target)) } is tagged red.
triage-tag-applied-black = { CAPITALIZE(THE($target)) } is tagged black.
triage-tag-examine-green = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-HAVE($target) } a [color=#5cc85c]green[/color] triage tag. Patient has minor injuries.
triage-tag-examine-yellow = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-HAVE($target) } a [color=#f0d048]yellow[/color] triage tag. Patient has non-life-threatening injuries.
triage-tag-examine-red = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-HAVE($target) } a [color=#de423c]red[/color] triage tag. Patient has life-threatening injuries.
triage-tag-examine-black = { CAPITALIZE(SUBJECT($target)) } { CONJUGATE-HAVE($target) } a [color=#8a8a98]black[/color] triage tag. Patient is deceased or is expected to die even with medical assistance.
triage-tag-remove-verb = Remove triage tag
triage-tag-removed = { CAPITALIZE(THE($target)) } is no longer tagged.
