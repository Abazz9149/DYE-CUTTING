using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class SafetyKitManager : MonoBehaviour
{
    [Header("UI References")]
    // public GameObject biometricMachine;
    public GameObject safetyWarning;
    public GameObject menuUI;
    // public TMP_InputField empIdField;
    // public TMP_InputField nameField;
    // public TMP_Text empNameDisplay;
    // public Button submitButton;

    [Header("Animation References")]
    // public Animator doorAnimator;

    [Header("Sound References")]
    public AudioSource audioSource;
    public AudioClip itemEquipAudioClip;

    private bool glovesWorn = false;
    private bool helmetWorn = false;
    private bool bootsWorn = false;

    private bool gogglesWorn = false;


    void Start()
    {
        // Disable button on start
        // submitButton.interactable = false;

        // submitButton.onClick.AddListener(OnSubmit);
    }

    void Update()
    {
        // Enable submit button only when all inputs are filled
        // submitButton.interactable = !string.IsNullOrEmpty(empIdField.text) && !string.IsNullOrEmpty(nameField.text);
    }

    public void OnItemSelected(GameObject item)
    {
        HandleClick(item.GetComponent<Collider>());
    }

    private void HandleClick(Collider col)
    {
        switch (col.tag)
        {
            case "Gloves":
                if (!glovesWorn)
                {
                    glovesWorn = true;
                    audioSource.PlayOneShot(itemEquipAudioClip);
                    Destroy(col.gameObject);
                    Debug.Log("Gloves worn");
                }
                break;

            case "Helmet":
                if (!helmetWorn)
                {
                    helmetWorn = true;
                    audioSource.PlayOneShot(itemEquipAudioClip);
                    Destroy(col.gameObject);
                    Debug.Log("Helmet worn");
                }
                break;

            case "Boots":
                if (!bootsWorn)
                {
                    bootsWorn = true;
                    audioSource.PlayOneShot(itemEquipAudioClip);
                    Destroy(col.gameObject);
                    Debug.Log("Boots worn");
                }
                break;

            case "goggles":
                if (!gogglesWorn)
                {
                    gogglesWorn = true;
                    audioSource.PlayOneShot(itemEquipAudioClip);
                    Destroy(col.gameObject);
                    Debug.Log("goggles worn");
                }
                break;
        }

        if (glovesWorn && helmetWorn && bootsWorn && gogglesWorn)
        {
            // All items worn, show input panel or proceed
            Debug.Log("All items worn! Proceeding to next step.");
            if (safetyWarning != null)
            {
                safetyWarning.SetActive(false);
                menuUI.gameObject.SetActive(true);
                //enable collider of antendance machine
                // if (biometricMachine != null)                {
                //     BoxCollider biometricMachineCollider = biometricMachine.GetComponent<BoxCollider>();
                //     biometricMachineCollider.enabled = true;
                // }

            }


        }

    }

    // private void OnSubmit()
    // {
    //     string empId = empIdField.text;
    //     string name = nameField.text;

    //     if (string.IsNullOrEmpty(empId) || string.IsNullOrEmpty(name))
    //     {
    //         Debug.LogWarning("Please fill in all fields.");
    //         return;
    //     }

    //     // Process the input data (e.g., save to database, display confirmation, etc.)
    //     Debug.Log($"Employee ID: {empId}, Name: {name}");

    //     empNameDisplay.text = name;
    //     doorAnimator.SetBool("IsOpenDoor", true);
    //     // Optionally, you can clear the input fields after submission
    //     empIdField.text = "";
    //     nameField.text = "";
    // }

}
