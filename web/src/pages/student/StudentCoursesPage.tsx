import { CourseCards } from '../../features/course/CourseCards';
import { StudyGroups } from '../../features/student/StudyGroups';

export function StudentCoursesPage() {
  return (
    <div className="space-y-8">
      <CourseCards />
      <StudyGroups />
    </div>
  );
}
