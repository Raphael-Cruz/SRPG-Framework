using System;
using UnityEngine;

// Este componente tornou-se obsoleto pois o botão de confirmação agora faz parte
// integrada do próprio ActionMenuUI (dentro do side action menu com as engrenagens).
[Obsolete("MovementConfirmUI foi absorvido pelo ActionMenuUI e ActionMenuController.")]
public class MovementConfirmUI : MonoBehaviour
{
    private void Awake()
    {
        // Se ainda estiver anexado a algum GameObject no projeto, desativa a si mesmo para evitar conflitos.
        gameObject.SetActive(false);
    }
}
