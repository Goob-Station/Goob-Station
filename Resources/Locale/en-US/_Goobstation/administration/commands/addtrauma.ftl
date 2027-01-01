cmd-addtrauma-desc = Gives a mob a trauma on a chosen limb or organ.
cmd-addtrauma-help = Usage: addtrauma <target> <limb/organ> <trauma> [severity]

cmd-addtrauma-hint-target = Mob
cmd-addtrauma-hint-location = Limb or organ
cmd-addtrauma-hint-trauma = Trauma
cmd-addtrauma-hint-severity = Severity (default { $default })
cmd-addtrauma-hint-limb = Limb
cmd-addtrauma-hint-organ = Organ

cmd-addtrauma-bad-location = { $target } has no limb or organ called '{ $location }'. Valid: { $valid }
cmd-addtrauma-bad-trauma = Unknown trauma '{ $trauma }'. Valid: { $valid }
cmd-addtrauma-wrong-location = { $trauma } can't be given to '{ $location }'. Valid: { $valid }
cmd-addtrauma-bad-severity = Severity '{ $severity }' has to be a number above 0.
cmd-addtrauma-success = Gave { $target } { $trauma } ({ $location }, severity { $severity }).
cmd-addtrauma-failure = Couldn't give { $target } { $trauma } ({ $location }). They may already have as many as they can, or the limb may be robotic.
