import json
import sys

import cv2
import mediapipe
import numpy

EXPECTED_ARGUMENT_COUNT = 3
MINIMUM_CONFIDENCE = 0.6


def track(video_path):
    capture = cv2.VideoCapture(video_path)
    assert capture.isOpened(), f"Cannot open {video_path}"
    frames_per_second = capture.get(cv2.CAP_PROP_FPS)
    solver = mediapipe.solutions.pose.Pose(
        static_image_mode=False,
        model_complexity=1,
        smooth_landmarks=False,
        min_detection_confidence=MINIMUM_CONFIDENCE,
        min_tracking_confidence=MINIMUM_CONFIDENCE,
    )
    image_points, world_points, visibility = [], [], []
    while True:
        available, frame = capture.read()
        if not available:
            break
        height, width = frame.shape[:2]
        result = solver.process(cv2.cvtColor(frame, cv2.COLOR_BGR2RGB))
        assert result.pose_landmarks, f"No pose found in frame {len(image_points)}"
        image_points.append([[p.x * width, p.y * height] for p in result.pose_landmarks.landmark])
        visibility.append([p.visibility for p in result.pose_landmarks.landmark])
        world_points.append([[p.x, p.y, p.z] for p in result.pose_world_landmarks.landmark])
    return {
        "fps": frames_per_second,
        "names": [landmark.name for landmark in mediapipe.solutions.pose.PoseLandmark],
        "image": numpy.round(image_points, 2).tolist(),
        "world": numpy.round(world_points, 5).tolist(),
        "visibility": numpy.round(visibility, 3).tolist(),
    }


def main():
    assert len(sys.argv) == EXPECTED_ARGUMENT_COUNT, "Usage: track_reference.py <video> <output.json>"
    tracked = track(sys.argv[1])
    with open(sys.argv[2], "w", encoding="utf-8") as handle:
        json.dump(tracked, handle)
    print("TRACKED", len(tracked["image"]), "frames")


if __name__ == "__main__":
    main()
