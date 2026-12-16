# Clean Windows project regression

The revised Morning scene is included in both runs. Times come from Unity Test Framework. They describe automated tests, not player completion times. Parameterized checks appear separately. See [the scenario matrix](../../DEMO_QA_MATRIX.md) for ordinary input and Windows coverage.

## [EditMode](night-EditMode.xml)

31 passed in 0.412 s with zero skipped.

|Test|Result|Seconds|
|---|---|---:|
|ApparitionRequiresBothGuiltAndEnabledEffects(60.0f,1.0f,False)|Passed|0.037|
|ApparitionRequiresBothGuiltAndEnabledEffects(60.1f,1.0f,True)|Passed|0.000|
|ApparitionRequiresBothGuiltAndEnabledEffects(100.0f,0.0f,False)|Passed|0.000|
|BribeRequiresTheWholeAmount(49,False)|Passed|0.008|
|BribeRequiresTheWholeAmount(50,True)|Passed|0.002|
|BribeRequiresTheWholeAmount(51,True)|Passed|0.001|
|ConfiscationKeepsPreviouslyOwnedRiskyFoodAndAgeKeepsDefinitionImmutable|Passed|0.098|
|ContaminationAffectsQualityIndependentlyOfFreshness|Passed|0.008|
|CorboModelResolvesToAnInstantiableRootGameObject("Campaign/Showcase")|Passed|0.010|
|CorboModelResolvesToAnInstantiableRootGameObject("Campaign/Standard")|Passed|0.005|
|CorboSchedule(3,9,0.0f,False)|Passed|0.001|
|CorboSchedule(4,3,0.0f,False)|Passed|0.000|
|CorboSchedule(4,4,0.5f,True)|Passed|0.000|
|CorboSchedule(5,0,1.0f,True)|Passed|0.000|
|CorboSchedule(6,5,0.9f,False)|Passed|0.000|
|CorboSchedule(7,9,0.0f,False)|Passed|0.000|
|CurrencyRejectsInvalidPurchasesAndDebtSettlesExactlyOnce|Passed|0.003|
|DebtSettlementRespectsTheExactThreshold(2999,False,2999)|Passed|0.001|
|DebtSettlementRespectsTheExactThreshold(3000,True,0)|Passed|0.001|
|DebtSettlementRespectsTheExactThreshold(3500,True,500)|Passed|0.001|
|GroceryMoneyIsCappedAndCannotBeCollectedTwice|Passed|0.002|
|HeatUsesConfiguredWantedThresholds(0.0f,1)|Passed|0.001|
|HeatUsesConfiguredWantedThresholds(20.0f,2)|Passed|0.000|
|HeatUsesConfiguredWantedThresholds(40.0f,3)|Passed|0.000|
|HeatUsesConfiguredWantedThresholds(65.0f,4)|Passed|0.000|
|HeatUsesConfiguredWantedThresholds(85.0f,5)|Passed|0.002|
|InventoryRejectsInvalidPortionsAndOverflowWithoutLosingStock|Passed|0.003|
|NewMenuItemsHaveUsableIcons|Passed|0.011|
|PauseRemainsOwnedUntilTheLastOverlayCloses|Passed|0.003|
|RecipeRequiresExactQuantitiesAndProcessing|Passed|0.003|
|ReserveRaguRequiresHeatAndPreservesSourceRisk|Passed|0.002|

## [PlayMode](night-PlayMode.xml)

20 passed in 733.865 s with zero skipped.

|Test|Result|Seconds|
|---|---|---:|
|AlleyMerchantUpdatesStockCashAndTrustAndDoesNotDuplicateLoot|Passed|4.737|
|AssistedSevenDaysEarnAndPayTheDebt|Passed|345.319|
|CookingLoopKeepsItsSourceUnderLoadAndStopsAtDayClose|Passed|5.957|
|CorboBribeChargesOnlyOnceAndInsufficientFundsPreservesSuspicion|Passed|5.499|
|CorboPatrolsTheKitchenAndContaminatedServiceHasConsequences|Passed|18.334|
|CuttingBoardUsesSpaceAndRetainsProgressWhenReleasedOrOutOfReach|Passed|9.418|
|DaySevenUnpaidCannotStartAnotherNight|Passed|32.441|
|DispenserKeyboardReturnAndPausedSummaryUseTheRealScene|Passed|7.562|
|GameKeyboardMovesPlayerAndControlsPauseCrouchAndLight|Passed|4.731|
|GamepadMovementNormalizesDiagonalsAndClearsHeldInputOnPause|Passed|4.640|
|LivePoliceArrestAndNightAmbienceUseActualSceneSystems|Passed|6.039|
|MarketSeparatesSpoiledStockAndShowsThePriceBeforeBuying|Passed|5.834|
|NewGameSpawnsPlayerAndResetsOnReturningToMenu|Passed|7.293|
|NightLootIsAwardedOnceAndArrestIsChargedOnce|Passed|5.701|
|PassiveStovesFinishWithoutThePlayerAndRejectRuinedFoodOnAPlate|Passed|13.509|
|ReserveMakesOneRiskyRaguAndTriggersConsequences|Passed|102.994|
|SaladModelReplacesOnlyACompletePreparedDish|Passed|5.161|
|StreetPoliceUseBakedPathsAndKeepVisualAndNoiseEvidenceSeparate|Passed|9.565|
|TenOrdersDuringOneShiftDoNotAccumulatePlatesOrDuplicatePayments|Passed|113.988|
|ThreeWindowOrdersCookAndPayThroughTheRealDeliveryCounter|Passed|25.087|
