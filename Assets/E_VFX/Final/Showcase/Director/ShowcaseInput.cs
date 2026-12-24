// VFXFinal · WP-18 · contrato v1
using UnityEngine;

namespace DaVinci.VFXFinal.Showcase
{
    /// <summary>
    /// ÚNICO lector de <c>UnityEngine.Input</c> (Input Manager legacy) del showcase. Traduce teclas a comandos del
    /// director (plan, 8.3):
    /// Tab modo · Flechas (o A/D) estación siguiente/anterior · 1 a 7 fila · Espacio pausa · R reiniciar · E o clic
    /// interacción · T recorrido · C cámara libre · F fichas · H ayuda.
    /// En cámara libre WASD mueve (Shift rápido, Q/Z baja/sube, botón derecho + mouse gira) y las flechas siguen
    /// navegando. Los tests no pasan por acá: llaman al director directo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShowcaseInput : MonoBehaviour
    {
        private static readonly KeyCode[] RowKeys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7,
        };

        private static readonly KeyCode[] RowKeypadKeys =
        {
            KeyCode.Keypad1, KeyCode.Keypad2, KeyCode.Keypad3, KeyCode.Keypad4, KeyCode.Keypad5, KeyCode.Keypad6, KeyCode.Keypad7,
        };

        [SerializeField] private ShowcaseDirector director;

        [Tooltip("Si es false no se lee el teclado (por ejemplo, durante una captura).")]
        [SerializeField] private bool inputEnabled = true;

        public bool InputEnabled
        {
            get => inputEnabled;
            set => inputEnabled = value;
        }

        /// <summary>Para builders.</summary>
        public void Configure(ShowcaseDirector target)
        {
            director = target;
        }

        private void Update()
        {
            if (!inputEnabled || director == null)
            {
                return;
            }

            IShowcaseCommandSink sink = director;
            bool free = director.Rig != null && director.Rig.Mode == CameraRigMode.Free;

            if (Input.GetKeyDown(KeyCode.Tab)) sink.Execute(ShowcaseCommand.ToggleMode, 0);
            if (Input.GetKeyDown(KeyCode.RightArrow) || (!free && Input.GetKeyDown(KeyCode.D))) sink.Execute(ShowcaseCommand.Next, 0);
            if (Input.GetKeyDown(KeyCode.LeftArrow) || (!free && Input.GetKeyDown(KeyCode.A))) sink.Execute(ShowcaseCommand.Previous, 0);
            for (int i = 0; i < RowKeys.Length; i++)
            {
                if (Input.GetKeyDown(RowKeys[i]) || Input.GetKeyDown(RowKeypadKeys[i]))
                {
                    sink.Execute(ShowcaseCommand.GotoRow, i);
                }
            }

            if (Input.GetKeyDown(KeyCode.Space)) sink.Execute(ShowcaseCommand.PauseResume, 0);
            if (Input.GetKeyDown(KeyCode.R)) sink.Execute(ShowcaseCommand.RestartLoop, 0);
            if (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0)) sink.Execute(ShowcaseCommand.Interact, 0);
            if (Input.GetKeyDown(KeyCode.T)) sink.Execute(ShowcaseCommand.Tour, 0);
            if (Input.GetKeyDown(KeyCode.C)) sink.Execute(ShowcaseCommand.FreeCamera, 0);
            if (Input.GetKeyDown(KeyCode.F)) sink.Execute(ShowcaseCommand.ToggleFichas, 0);
            if (Input.GetKeyDown(KeyCode.H)) sink.Execute(ShowcaseCommand.Help, 0);

            if (free)
            {
                var move = new Vector3(Axis(KeyCode.D, KeyCode.A), Axis(KeyCode.Z, KeyCode.Q), Axis(KeyCode.W, KeyCode.S));
                Vector2 look = Input.GetMouseButton(1)
                    ? new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"))
                    : Vector2.zero;
                bool fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                director.FreeCameraInput(move, look, fast);
            }
        }

        private static float Axis(KeyCode positive, KeyCode negative)
        {
            float value = 0f;
            if (Input.GetKey(positive))
            {
                value += 1f;
            }

            if (Input.GetKey(negative))
            {
                value -= 1f;
            }

            return value;
        }
    }
}
