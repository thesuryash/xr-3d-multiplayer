using UnityEngine;

namespace XRMultiplayer
{
    /// <summary>
    /// ScriptableObject that holds a structured lesson: a title plus an ordered
    /// list of slides (title, body text, optional image). Create via:
    /// Assets > Create > XR Classroom > Lesson Plan
    /// </summary>
    [CreateAssetMenu(fileName = "NewLessonPlan", menuName = "XR Classroom/Lesson Plan")]
    public class LessonPlan : ScriptableObject
    {
        [System.Serializable]
        public struct Slide
        {
            public string title;

            [TextArea(3, 8)]
            public string body;

            [Tooltip("Optional image displayed alongside the slide text")]
            public Texture2D image;
        }

        public string lessonTitle;

        [Tooltip("Ordered list of slides the instructor steps through")]
        public Slide[] slides;

        public int SlideCount => slides?.Length ?? 0;

        public bool TryGetSlide(int index, out Slide slide)
        {
            if (slides == null || index < 0 || index >= slides.Length)
            {
                slide = default;
                return false;
            }
            slide = slides[index];
            return true;
        }
    }
}
