## Prep surface

food-prep-verb = Prepare food
food-prep-nothing = You can't make anything with what's on the board.
food-prep-start = You start making {$result}.
food-prep-missing = Some of the ingredients are gone.
food-prep-done = You make {THE($result)}.

## Appliances

cooking-appliance-full = {CAPITALIZE(THE($appliance))} is full.
cooking-appliance-turn-on = Turn on
cooking-appliance-turn-off = Turn off
cooking-appliance-eject = Take everything out
cooking-appliance-examine-on = It's [color=green]on[/color].
cooking-appliance-examine-off = It's [color=gray]off[/color].
cooking-appliance-examine-contents = There {$count ->
    [one] is [color=yellow]1[/color] thing
   *[other] are [color=yellow]{$count}[/color] things
} inside.

cooking-progress-examine = It's about [color=yellow]{$percent}%[/color] done {$method}.
cooking-progress-burning = It's starting to [color=red]burn[/color]!

## Methods

cooking-method-assemble = Cutting board
cooking-method-microwave = Microwave
cooking-method-oven = Oven
cooking-method-griddle = Griddle or grill
cooking-method-fry = Deep fryer
cooking-method-pot = Soup pot
cooking-method-process = Food processor
cooking-method-roll = Rolling pin
cooking-method-dry = Drying rack

cooking-verb-assemble = assembling
cooking-verb-microwave = microwaving
cooking-verb-oven = baking
cooking-verb-griddle = searing
cooking-verb-fry = frying
cooking-verb-pot = boiling
cooking-verb-process = processing
cooking-verb-roll = rolling
cooking-verb-dry = drying

cooking-tag-meat = any meat

## Groups

cooking-group-pizza = Pizza
cooking-group-savory = Savory
cooking-group-breads = Breads
cooking-group-breakfast = Breakfast
cooking-group-moth = Moth
cooking-group-pasta = Pasta
cooking-group-dessert = Dessert
cooking-group-soup = Soup
cooking-group-pie = Pie
cooking-group-bars-and-cookies = Bars and Cookies
cooking-group-cake = Cake
cooking-group-salad = Salad
cooking-group-other = Other
cooking-group-medicinal = Medicinal
cooking-group-secret = Secret
cooking-group-basics = Basics
cooking-group-burgers = Burgers
cooking-group-sandwiches = Sandwiches
cooking-group-pastries = Pastries
cooking-group-frozen = Frozen Treats
cooking-group-mexican = Mexican
cooking-group-lizard = Tiziran
cooking-group-martian = Martian

## Quality

food-quality-examine = It looks [color=yellow]{$quality ->
    [1] decent
    [2] good
    [3] very good
    [4] excellent
   *[5] masterful
}[/color]. Whoever takes the first bite is in for a treat.
food-quality-examine-bitten = It looks [color=yellow]{$quality ->
    [1] decent
    [2] good
    [3] very good
    [4] excellent
   *[5] masterful
}[/color], but someone already took a bite.

## Deep fryer

deep-fryer-examine-oil = The oil vat holds [color=yellow]{$amount}u[/color] of oil.
deep-fryer-examine-low-oil = The oil vat holds [color=red]{$amount}u[/color] of oil. It needs at least {$minimum}u to work.

deep-fried-name-1 = lightly-fried {$baseName}
deep-fried-name-2 = fried {$baseName}
deep-fried-name-3 = deep-fried {$baseName}
deep-fried-examine-1 = It's been dipped in hot oil.
deep-fried-examine-2 = It's golden and crispy.
deep-fried-examine-3 = It's fried to a deep brown crust.

grilled-food-name-1 = lightly-grilled {$name}
grilled-food-name-2 = grilled {$name}
grilled-food-name-3 = heavily grilled {$name}
grilled-food-name-4 = Powerfully Grilled {$name}
grilled-food-desc-1 = {$desc} It's been lightly grilled.
grilled-food-desc-2 = {$desc} It's been grilled.
grilled-food-desc-3 = {$desc} It's been heavily grilled.
grilled-food-desc-4 = A Powerfully Grilled {$name}. Reminds you of your wife, wait, no, it's prettier!

## Fuel

cooking-fuel-full = {CAPITALIZE(THE($appliance))} can't take any more fuel.
cooking-fuel-added = You feed {THE($fuel)} into {THE($appliance)}.
cooking-fuel-examine = It has enough fuel for about [color=yellow]{$seconds}[/color] seconds.

## Soup pot

cooking-pot-added = You drop {THE($item)} into {THE($pot)}.
cooking-pot-custom = You smell something gross coming from {THE($pot)}.
metamorphic-name-bowl = bowl of {$reagent}
cooking-pot-eject = Take out ingredients
cooking-pot-examine-header = It has these ingredients in it:
cooking-pot-examine-item = - {$item}
cooking-pot-cooked = {CAPITALIZE(THE($pot))} bubbles as the ingredients cook down.

## Food sequence dispensers

food-dispenser-make = Make {$item}
food-dispenser-selected = Now dispensing {$item}.
food-dispenser-missing = It doesn't have enough ingredients for that.
food-dispenser-none-selected = Pick what to dispense first.
food-dispenser-cannot-add = That won't go on {THE($target)}.
food-dispenser-examine = It's set to dispense [color=yellow]{$item}[/color].
food-dispenser-none = nothing

food-sequence-ice-cream-gen = {$content} ice cream
food-sequence-ice-cream-separator = {" "}and{" "}
food-sequence-content-ice-cream-vanilla = vanilla
food-sequence-content-ice-cream-chocolate = chocolate
food-sequence-content-ice-cream-berry = berry
food-sequence-content-ice-cream-lemon = lemon
food-sequence-content-ice-cream-banana = banana
food-sequence-content-ice-cream-cherry = cherry
food-sequence-content-ice-cream-orange = orange

## Coffeemaker

coffeemaker-brew = Brew
coffeemaker-take = Take {$item}
coffeemaker-busy = It's already brewing.
coffeemaker-unpowered = It has no power.
coffeemaker-no-cartridge = There's no coffee cartridge in it.
coffeemaker-cartridge-empty = The cartridge is spent.
coffeemaker-no-pot = There's no coffee pot in it.
coffeemaker-pot-full = The coffee pot is already full.
coffeemaker-stock-full = It can't hold any more of those.
coffeemaker-examine-cartridge = The cartridge has [color=yellow]{$charges}[/color] brews left.
coffeemaker-examine-stock = It has [color=yellow]{$count}[/color] × {$item} stocked.
coffeemaker-slot-pot = Coffee pot
coffeemaker-slot-cartridge = Cartridge
coffee-cartridge-examine = It has [color=yellow]{$charges}[/color] brews left.

## Guidebook

guidebook-meal-ingredients-header = Ingredients
guidebook-meal-tools-header = Tools
guidebook-meal-products-header = Makes
guidebook-meal-result-count = {$name} × {$count}
guidebook-meal-method = [bold]{$method}[/bold], {$seconds}s
guidebook-meal-temperature = at {$temperature}K or hotter
guidebook-meal-solid = [bold]{$ingredient}[/bold]
guidebook-meal-count = × {$amount}
guidebook-meal-tag = [bold]{$tag}[/bold]
guidebook-meal-group = [bold]any {$group}[/bold]
guidebook-meal-reagent-color = [color={$color}]■[/color]
guidebook-meal-reagent = [bold]{$reagent}[/bold]
guidebook-meal-reagent-amount = × {$amount}u
guidebook-meal-quality = Quality: [color=yellow]{$stars}[/color]
guidebook-meal-buff = Buff: {$buff}
guidebook-meal-source-link = [textlink="(recipe)" link="{$guide}"]
guidebook-meal-used-in = Used in: {$recipes}
guidebook-meal-used-in-link = [textlink="{$name}" link="{$guide}"]

guide-entry-cooking = Cooking
guide-entry-cooking-basics-recipes = Basics
guide-entry-burger-recipes = Burgers
guide-entry-sandwich-recipes = Sandwiches
guide-entry-pastry-recipes = Pastries
guide-entry-frozen-recipes = Frozen Treats
guide-entry-mexican-recipes = Mexican
guide-entry-lizard-recipes = Tiziran
guide-entry-martian-recipes = Martian

## Alerts

alerts-food-haste-name = Well Fed
alerts-food-haste-desc = That meal put a spring in your step. You move and work a little faster.
alerts-food-chill-name = Cooling Off
alerts-food-chill-desc = Nothing beats ice cream on a hot day. Your body stays cooler.
alerts-food-grounded-name = Grounded
alerts-food-grounded-desc = That meal made you feel like a superconductor. Electricity passes you by.
alerts-food-mute-name = Speechless
alerts-food-mute-desc = ...
alerts-food-waddle-name = Waddling
alerts-food-waddle-desc = That meal makes you want to joke around.
alerts-food-ashstorm-name = Ashstorm-proof
alerts-food-ashstorm-desc = That meal makes you feel born on Lavaland. Ash storms can't touch you.
alerts-food-italian-name = Linguini Embrace
alerts-food-italian-desc = You feel a sudden urge to gesticulate wildly.
alerts-food-french-name = Café Chic
alerts-food-french-desc = Suddenly, everything seems worthy of a passionate debate.

## Reagents

reagent-name-soup-tomato = tomato soup
reagent-desc-soup-tomato = Warm, red and comforting.
reagent-name-love = love
reagent-desc-love = The secret ingredient.
reagent-love-effect-1 = You feel loved.
reagent-love-effect-2 = Someone put their heart into this.
flavor-complex-love = like it was made with love

## Chef's kiss

chef-kiss-verb = Give a chef's kiss
chef-kiss-self = You give {THE($food)} a chef's kiss.
chef-kiss-others = {CAPITALIZE(THE($user))} gives {THE($food)} a chef's kiss.
chef-kiss-examine = A chef's kiss would bring out something special in {THE($food)}.
plate-slot-food = Food

## Ingredient reagents

reagent-name-sprinkles = sprinkles
reagent-desc-sprinkles = Colourful bits of sugar for decorating sweets.
reagent-name-caramel = caramel
reagent-desc-caramel = Sugar, heated until it turns golden and sticky.
reagent-name-peanut-butter = peanut butter
reagent-desc-peanut-butter = A thick, nutty spread.
reagent-name-vanilla = vanilla
reagent-desc-vanilla = Sweet, fragrant vanilla extract.
reagent-name-cherry-jelly = cherry jelly
reagent-desc-cherry-jelly = A sweet jelly made from cherries.
reagent-name-blue-cherry-jelly = blue cherry jelly
reagent-desc-blue-cherry-jelly = A sweet jelly made from blue cherries.
reagent-name-honey = honey
reagent-desc-honey = Sweet, sticky and golden.
reagent-name-korta-flour = korta flour
reagent-desc-korta-flour = A coarse flour ground from korta nuts. A lizard staple.
reagent-name-korta-nectar = korta nectar
reagent-desc-korta-nectar = Sweet nectar pressed from korta nuts.
reagent-name-korta-milk = korta milk
reagent-desc-korta-milk = A nutty milk made from korta nuts.
reagent-name-char = char
reagent-desc-char = Smoky, burnt bits from the grill.
reagent-name-martian-batter = martian batter
reagent-desc-martian-batter = A batter used in Martian cooking.
reagent-name-juice-blumpkin = blumpkin juice
reagent-desc-juice-blumpkin = A thick blue juice from a blumpkin. Tastes awful.
reagent-name-yoghurt = yoghurt
reagent-desc-yoghurt = Thick, tangy cultured cream.
reagent-name-worcestershire = worcestershire sauce
reagent-desc-worcestershire = A savoury fermented sauce.
reagent-name-pancake-batter = pancake batter
reagent-desc-pancake-batter = A runny batter for pancakes.
reagent-name-red-bay = red bay
reagent-desc-red-bay = A spicy seasoning blend.
reagent-name-gravy = gravy
reagent-desc-gravy = A rich brown sauce for pouring over food.
reagent-name-dashi = dashi
reagent-desc-dashi = A light stock that forms the base of many soups.
reagent-name-cornmeal-batter = cornmeal batter
reagent-desc-cornmeal-batter = A batter for cornbread.
reagent-name-laugh-syrup = laugh syrup
reagent-desc-laugh-syrup = A sweet syrup pressed from laughin' peas.
reagent-name-teriyaki = teriyaki sauce
reagent-desc-teriyaki = A sweet and savoury glaze.
reagent-name-curry-powder = curry powder
reagent-desc-curry-powder = A warm blend of ground spices.
reagent-name-corn-starch = corn starch
reagent-desc-corn-starch = A fine white powder made from corn.
reagent-name-curry-sauce = curry sauce
reagent-desc-curry-sauce = A spiced sauce for curries.
reagent-name-chocolate-pudding = chocolate pudding
reagent-desc-chocolate-pudding = A smooth, rich chocolate pudding.
reagent-name-vanilla-pudding = vanilla pudding
reagent-desc-vanilla-pudding = A smooth vanilla pudding.
reagent-name-rice-flour = rice flour
reagent-desc-rice-flour = Flour ground from rice.
reagent-name-olive-paste = olive paste
reagent-desc-olive-paste = Crushed olives. Press it with water for olive oil.
reagent-name-coconut-milk = coconut milk
reagent-desc-coconut-milk = A creamy milk pressed from coconuts.
reagent-name-juice-peach = peach juice
reagent-desc-juice-peach = Sweet juice from peaches.
reagent-name-menthol = menthol
reagent-desc-menthol = A cooling extract from mint.
reagent-name-mint-extract = mint extract
reagent-desc-mint-extract = Concentrated mint flavouring.
reagent-name-liquid-gibs = liquid gibs
reagent-desc-liquid-gibs = Blended meat. You don't want to know.
reagent-name-pickle-juice = pickle juice
reagent-desc-pickle-juice = Salty, sour brine.
reagent-name-whipped-cream = whipped cream
reagent-desc-whipped-cream = Light, fluffy whipped cream.
reagent-name-corn-syrup = corn syrup
reagent-desc-corn-syrup = A very sweet syrup made from corn starch.
reagent-name-liquid-electricity = liquid electricity
reagent-desc-liquid-electricity = It crackles in the glass.

flavor-complex-caramel = like caramel
flavor-complex-vanilla = like vanilla
flavor-complex-coconut = like coconut
flavor-complex-peach = like peaches
flavor-complex-pickle = like pickles

## Custom food

food-sequence-custom-separator = ,{" "}
food-sequence-custom-sandwich-gen = sandwich with {$content}
food-sequence-custom-pizza-gen = pizza with {$content}
food-sequence-custom-pasta-gen = pasta with {$content}
food-sequence-custom-salad-gen = salad with {$content}
food-sequence-custom-pie-gen = pie with {$content}
