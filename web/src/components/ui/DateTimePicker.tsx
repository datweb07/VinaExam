import { Calendar, Clock } from 'lucide-react';
import { forwardRef } from 'react';
import { Input, type InputProps } from './Input';

export type DatePickerProps = Omit<InputProps, 'type' | 'leftIcon'>;

export const DatePicker = forwardRef<HTMLInputElement, DatePickerProps>((props, ref) => (
  <Input ref={ref} type="date" leftIcon={<Calendar className="h-4 w-4" />} {...props} />
));
DatePicker.displayName = 'DatePicker';

export type TimePickerProps = Omit<InputProps, 'type' | 'leftIcon'>;

export const TimePicker = forwardRef<HTMLInputElement, TimePickerProps>((props, ref) => (
  <Input ref={ref} type="time" leftIcon={<Clock className="h-4 w-4" />} {...props} />
));
TimePicker.displayName = 'TimePicker';
