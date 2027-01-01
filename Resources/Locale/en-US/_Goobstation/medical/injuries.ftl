injury-part =
    { $symmetry ->
        [Left] left { $type }
        [Right] right { $type }
       *[other] { $type }
    }

artery-pressure-verb = Press on { $part } wound
artery-pressure-start = { CAPITALIZE(THE($user)) } presses down hard on { THE($target) }'s { $part }.

dislocation-induced = Your { $part } pops out of its socket!
dislocation-arm-limp = Your arm hangs limp!
dislocation-hand-disabled = Dislocated
dislocation-treat-verb = Pop { $part } back in
dislocation-treat-start = { CAPITALIZE(THE($user)) } takes hold of { THE($target) }'s { $part }.
dislocation-treat-success = { CAPITALIZE(THE($target)) }'s { $part } pops back into place!
dislocation-treat-fail = { CAPITALIZE(THE($target)) }'s { $part } slips and stays out of place!

fracture-strain = Something grinds inside your leg!
concussion-induced = Your head is ringing!
collapsed-lung-induced = You can't catch your breath!

splint-nothing = { CAPITALIZE(THE($target)) } has no broken limb to splint.
splint-start = { CAPITALIZE(THE($user)) } starts splinting { THE($target) }'s { $part }.
splint-success = { CAPITALIZE(THE($target)) }'s { $part } is splinted.
plaster-cast-nothing = { CAPITALIZE(THE($target)) } has no broken limb to put in a cast.
plaster-cast-start = { CAPITALIZE(THE($user)) } starts putting { THE($target) }'s { $part } in a cast.
plaster-cast-success = { CAPITALIZE(THE($target)) }'s { $part } is set in a cast.
rib-wrap-nothing = { CAPITALIZE(THE($target)) } has no broken ribs or hips to wrap.
rib-wrap-start = { CAPITALIZE(THE($user)) } starts wrapping { THE($target) }'s { $part }.
rib-wrap-success = { CAPITALIZE(THE($target)) }'s { $part } is wrapped tight.
neck-brace-nothing = { CAPITALIZE(THE($target)) } has no broken bones to brace there.
neck-brace-start = { CAPITALIZE(THE($user)) } starts fitting a brace around { THE($target) }'s neck.
neck-brace-success = { CAPITALIZE(THE($target)) }'s neck is held in place.
bone-mended = Your { $part } feels solid again.
shrapnel-nothing = { CAPITALIZE(THE($target)) } has no shrapnel you can reach.
shrapnel-start = { CAPITALIZE(THE($user)) } starts digging shrapnel out of { THE($target) }'s { $part }.
shrapnel-success = A piece of shrapnel comes out of { THE($target) }'s { $part }!
chest-seal-nothing = { CAPITALIZE(THE($target)) } has no open chest wound to seal.
chest-seal-start = { CAPITALIZE(THE($user)) } starts sealing { THE($target) }'s { $part }.
chest-seal-success = { CAPITALIZE(THE($target)) }'s { $part } is sealed.

penlight-eyes-covered = { CAPITALIZE(THE($item)) } is in the way.
penlight-pupils-normal = { CAPITALIZE(POSS-ADJ($target)) } pupils look normal.
penlight-pupils-uneven = { CAPITALIZE(POSS-ADJ($target)) } pupils are uneven.
penlight-pupils-sluggish = { CAPITALIZE(POSS-ADJ($target)) } pupils barely react.
penlight-pupils-constricted = { CAPITALIZE(POSS-ADJ($target)) } pupils are tiny.
penlight-pupils-dilated = { CAPITALIZE(POSS-ADJ($target)) } pupils are huge.
penlight-pupils-fixed = { CAPITALIZE(POSS-ADJ($target)) } pupils don't react at all.

stethoscope-heart-steady = You hear a steady heartbeat.
stethoscope-heart-fast = You hear a fast heartbeat.
stethoscope-heart-weak = You hear a slow, faint heartbeat.
stethoscope-heart-racing = You hear a frantic, uneven heartbeat.
stethoscope-heart-none = You hear no heartbeat.
stethoscope-heart-recovering = It sounds weak, like it stopped recently.
stethoscope-heart-murmur = Something in the heart sounds damaged.
stethoscope-lung-mild = One lung sounds faint.
stethoscope-lung-moderate = One lung barely moves any air.
stethoscope-lung-severe = One lung is silent.

blood-scanner-start = { CAPITALIZE(THE($user)) } pricks { THE($target) } with a needle.
blood-scanner-tear = The needle tears out of { THE($target) }!
blood-scanner-title = Blood scanner
blood-scanner-no-reading = No reading
blood-scanner-level = { $level }% blood
blood-scanner-type = Type { $type }
blood-scanner-low-oxygen = Low blood oxygen
blood-scanner-chemicals = Chemicals
blood-scanner-no-chemicals = None found

bandage-applied = You wrap the { $part }.
bandage-nothing-bleeding = There's no bleeding that isn't already bandaged.
bandage-soaked-through = The bandage on { THE($target) }'s { $part } soaks through and falls off!
