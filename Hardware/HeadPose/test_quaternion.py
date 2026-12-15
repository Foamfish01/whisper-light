"""学生补空后的自查。未填写时出现 NotImplementedError 是预期结果。"""
import math
import unittest
from TODO_quaternion import axis_angle_to_quaternion as convert


class QuaternionExerciseTests(unittest.TestCase):
    def check_q(self, actual, expected):
        self.assertEqual(len(actual),4)
        for a,b in zip(actual,expected): self.assertAlmostEqual(a,b,places=7)

    def test_zero(self):
        self.check_q(convert(0,1,0,0),(1,0,0,0))

    def test_z_quarter_turn(self):
        s=math.sqrt(.5)
        self.check_q(convert(math.pi/2,0,0,1),(s,0,0,s))

    def test_x_half_turn(self):
        self.check_q(convert(math.pi,1,0,0),(0,1,0,0))

    def test_nonunit_axis(self):
        self.check_q(convert(math.pi,1,1,1),(0,1/math.sqrt(3),1/math.sqrt(3),1/math.sqrt(3)))

    def test_invalid_axis(self):
        with self.assertRaises(ValueError): convert(1,0,0,0)


if __name__ == "__main__": unittest.main()
