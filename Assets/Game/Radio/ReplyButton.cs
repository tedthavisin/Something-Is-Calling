using LookoutTower;
using UnityEngine;

namespace SomethingIsCalling
{
    /// <summary>One row of the <see cref="ReplyPanel"/>. Desktop: <b>E</b>. VR: the trigger, or call <see cref="Press"/> from a poke.</summary>
    public class ReplyButton : MonoBehaviour, IInteractable
    {
        public ReplyPanel panel;
        public TextMesh label;
        [Tooltip("The part that dips when pressed.")]
        public Transform cap;

        int _index;
        string _caption = "";
        float _readyAt;
        Vector3 _capRest;

        public string Prompt => $"Say: \"{_caption}\"";

        void Awake()
        {
            if (cap != null) _capRest = cap.localPosition;
        }

        public void Set(int index, RadioLine reply)
        {
            _index = index;
            _caption = reply.caption;
            if (label != null) label.text = $"{index + 1}  {RadioHandset.Wrap(reply.caption, 44)}";
        }

        public void Interact() => Press();

        public void Press()
        {
            if (panel == null || Time.time < _readyAt) return;   // one press per poke
            _readyAt = Time.time + 0.5f;
            panel.Pick(_index);
        }

        void Update()
        {
            if (cap == null) return;
            var target = Time.time < _readyAt - 0.35f ? _capRest + Vector3.forward * 0.006f : _capRest;
            cap.localPosition = Vector3.MoveTowards(cap.localPosition, target, 0.1f * Time.deltaTime);
        }
    }
}
