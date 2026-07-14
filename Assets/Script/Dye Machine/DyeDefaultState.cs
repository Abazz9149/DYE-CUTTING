// using UnityEngine;

// /// <summary>
// /// Attach this script to the NEW DYE object only (not the old dye).
// /// Sets IsDyeOn = true immediately on Start so it's ready by default.
// /// The DyePressController will set it to false when Cycle 2 begins.
// /// </summary>
// [RequireComponent(typeof(Animator))]
// public class DyeDefaultState : MonoBehaviour
// {
//     private const string PARAM_IS_DYE_ON = "IsDyeOn";

//     private void Start()
//     {
//         Animator anim = GetComponent<Animator>();
//         anim.SetBool(PARAM_IS_DYE_ON, true);
//         Debug.Log($"[DyeDefaultState] IsDyeOn = true set on: {gameObject.name}");
//     }
// }
