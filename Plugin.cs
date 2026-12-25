using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace CoffeeInBottleMod
{
    [BepInPlugin("com.sailwind.coffeeinbottle", "Coffee In Bottle & Kettle 10", "1.5.0")]
    public class CoffeeBottlePlugin : BaseUnityPlugin
    {
        private void Awake()
        {
            var harmony = new Harmony("com.sailwind.coffeeinbottle");
            harmony.PatchAll();
            Logger.LogInfo("Coffee In Bottle & Kettle 10 모드가 로드되었습니다.");
        }
    }

    // 1. 주전자(ShipItemKettle) 로드 시 용량(capacity)을 10으로 설정
    [HarmonyPatch(typeof(ShipItemKettle), "OnLoad")]
    public class KettleCapacityPatch
    {
        static void Prefix(ref float ___capacity)
        {
            ___capacity = 10f;
        }
    }

    // 공통 검사 헬퍼: 주전자의 음료가 완전히 다 끓여졌는지 확인
    public static class KettleHelper
    {
        public static bool IsFullyBrewed(ShipItemKettle kettle)
        {
            // 주전자에 물이 있고, 끓여진 양(currentCookedTeaAmount)이 현재 물의 양 이상일 때만 true
            return kettle.currentWater > 0f && kettle.currentCookedTeaAmount >= kettle.currentWater - 0.01f;
        }
    }

    // 2-A. [주전자를 들고 -> 병을 클릭할 때] 완전히 끓여진 차/커피만 따르기
    [HarmonyPatch(typeof(ShipItemBottle), "OnItemClick")]
    public class BottleOnItemClickPatch
    {
        static bool Prefix(ShipItemBottle __instance, PickupableItem heldItem, ref bool __result)
        {
            ShipItemKettle kettle = heldItem.GetComponent<ShipItemKettle>();
            float cap = __instance.GetCapacity();

            // 주전자를 들고 있고, 대상이 병(용량 3 초과 ~ 30 미만)인 경우
            if (kettle != null && cap > 3f && cap < 30f)
            {
                if (!__instance.sold || !kettle.sold)
                {
                    __result = false;
                    return false;
                }

                // 완전히 끓여졌고, 병이 비어있거나 같은 종류의 음료가 들어있는 경우만 실행
                if (KettleHelper.IsFullyBrewed(kettle) && (__instance.health <= 0f || __instance.amount == (float)kettle.currentTeaType))
                {
                    kettle.PourTea(__instance);
                    __instance.UpdateLookText();
                    __instance.itemRigidbodyC.UpdateMass();
                    Debug.Log("Poured brewed tea/coffee into bottle (held kettle).");
                }

                __result = false;
                return false;
            }

            return true;
        }
    }

    // 2-B. [병을 들고 -> 주전자를 클릭할 때] 완전히 끓여진 차/커피만 따르기 (기존 물 붓기 기능 유지)
    [HarmonyPatch(typeof(ShipItemKettle), "OnItemClick")]
    public class KettleOnItemClickPatch
    {
        static bool Prefix(ShipItemKettle __instance, PickupableItem heldItem, ref bool __result)
        {
            ShipItemBottle bottle = heldItem.GetComponent<ShipItemBottle>();
            if (bottle != null)
            {
                float cap = bottle.GetCapacity();
                // 물병(amount == 1f)을 들고 클릭한 경우는 원본 로직(주전자에 물 채우기)으로 넘김
                if (bottle.amount == 1f && bottle.health > 0f)
                {
                    return true;
                }

                // 일반병/대용량병(3 초과 ~ 30 미만)을 들고 주전자를 클릭한 경우
                if (cap > 3f && cap < 30f)
                {
                    if (!__instance.sold || !bottle.sold)
                    {
                        __result = false;
                        return false;
                    }

                    // 완전히 끓여졌고, 병이 비어있거나 같은 종류의 음료가 들어있는 경우만 실행
                    if (KettleHelper.IsFullyBrewed(__instance) && (bottle.health <= 0f || bottle.amount == (float)__instance.currentTeaType))
                    {
                        __instance.PourTea(bottle);
                        bottle.UpdateLookText();
                        bottle.itemRigidbodyC.UpdateMass();
                        Debug.Log("Poured brewed tea/coffee into bottle (held bottle).");
                    }

                    __result = false;
                    return false;
                }
            }

            return true;
        }
    }

    // 3. 일반병/대용량병에는 Mug 컴포넌트가 없으므로 PourTea 내부의 NullReferenceException 방지
    [HarmonyPatch(typeof(ShipItemKettle), "PourTea")]
    public class KettlePourTeaPatch
    {
        static bool Prefix(ShipItemKettle __instance, ShipItemBottle targetMug)
        {
            if (targetMug.GetComponent<Mug>() != null)
            {
                return true;
            }

            float remainingCapacity = __instance.currentWater;
            if (remainingCapacity > targetMug.GetRemainingCapacity())
            {
                remainingCapacity = targetMug.GetRemainingCapacity();
            }

            if (remainingCapacity > __instance.currentCookedTeaAmount)
            {
                targetMug.amount = 1f;
            }
            else
            {
                targetMug.amount = (float)__instance.currentTeaType;
            }

            __instance.currentWater -= remainingCapacity;
            __instance.currentTeaAmount -= remainingCapacity;
            __instance.currentCookedTeaAmount -= remainingCapacity;

            if (__instance.currentWater < 0f) __instance.currentWater = 0f;
            if (__instance.currentTeaAmount < 0f) __instance.currentTeaAmount = 0f;
            if (__instance.currentCookedTeaAmount < 0f) __instance.currentCookedTeaAmount = 0f;

            targetMug.health += remainingCapacity;
            UISoundPlayer.instance.PlayLiquidPourSound();

            __instance.UpdateLookText();
            __instance.itemRigidbodyC.UpdateMass();

            return false;
        }
    }
}
