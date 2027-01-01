heart-rate-racing = Your heart is racing out of control!
heart-rate-calmed = { CAPITALIZE(POSS-ADJ($target)) } heartbeat settles down.
cardiac-arrest-self = Your chest clenches and your heart stops!
cardiac-arrest-restarted = { CAPITALIZE(POSS-ADJ($target)) } heart starts beating again!
cardiac-arrest-shock-failed = { CAPITALIZE(POSS-ADJ($target)) } heart fails to respond.
cardiac-arrest-caused = { CAPITALIZE(POSS-ADJ($target)) } heart stops!
defibrillator-too-weak = Shock too weak to revive patient.

heart-rhythm-steady = Steady
heart-rhythm-racing = Racing
heart-rhythm-stopped = No heartbeat

brain-oxygen-blue-lips = [color=#6f8fd6]{ CAPITALIZE(POSS-ADJ($target)) } lips are blue.[/color]

drag-bleed-puller = Dragging { THE($target) } leaves a trail of blood!
drag-bleed-crawling = Crawling tears at your wounds!

alerts-racing-heart-name = Racing heart
alerts-racing-heart-desc = Your heart is beating dangerously fast. If it doesn't calm down soon, it will stop.
alerts-weak-heart-name = Weak heart
alerts-weak-heart-desc = Your heart is still recovering. Rest in a bed and don't run around, or it could give out again.
alerts-cardiac-arrest-name = Cardiac arrest
alerts-cardiac-arrest-desc = Your heart has stopped. You need a defibrillator, right now.

manual-defibrillator-title = Defibrillator
manual-defibrillator-low = Low
manual-defibrillator-standard = Standard
manual-defibrillator-high = High
manual-defibrillator-no-patient = No patient
manual-defibrillator-no-rate = -- BPM
manual-defibrillator-rate = { $rate } BPM

life-support-connected = You hook { THE($target) } up to the machine.

weak-heart-strained = Your chest aches. Slow down!
weak-heart-recovered = Your heart feels strong again.

entity-effect-guidebook-restart-heart =
    { $chance ->
        [1] Has
       *[other] Has a { NATURALPERCENT($chance, 2) } chance to have
    } a { NATURALPERCENT($restart, 2) } chance to restart a stopped heart
entity-effect-guidebook-raise-heart-rate =
    { $chance ->
        [1] Raises
       *[other] Has a { NATURALPERCENT($chance, 2) } chance to raise
    } the heart rate{ $dangerous ->
        [true] { " " }to dangerous levels
       *[false] { "" }
    }
entity-effect-guidebook-lower-heart-rate =
    { $chance ->
        [1] Lowers
       *[other] Has a { NATURALPERCENT($chance, 2) } chance to lower
    } the heart rate
entity-effect-guidebook-adjust-concussion =
    { $chance ->
        [1] { $heals ->
            [true] Eases
           *[false] Worsens
        }
       *[other] Has a { NATURALPERCENT($chance, 2) } chance to { $heals ->
            [true] ease
           *[false] worsen
        }
    } concussions
