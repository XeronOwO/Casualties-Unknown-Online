// recipe: shared-recipe-visibility
// args: mode=s index=n
// requires: shared-recipe-visibility
// serves: shared-skill-gated-recipe-discovery — inspect a recipient's open list after another member's Intelligence discovery
// returns: ok, mode, index, localIntelligence, recipeIntelligence, nativeVisible, specialKnown, rowBound, matchingRows, panelOpen, error
//
// `observe` opens the native crafting panel, clears its current filter, and reads the row bound to the requested recipe.
// The caller supplies the index returned by the member that crossed the Intelligence boundary. The recipe remains above
// the observer's native visibility threshold, so a passing row proves shared visibility rather than a local skill change.
((System.Func<string>)(() => { var requestedIndex = (int)({{n:index}}); return AcceptanceSharedRecipeVisibility.Observe(requestedIndex); }))()
