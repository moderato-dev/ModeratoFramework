import type { UiComponents } from '@moderato-dev/ui-contracts';
import { Button } from './actions/Button/Button.js';
import { Link } from './actions/Link/Link.js';
import { DescriptionList } from './data/DescriptionList/DescriptionList.js';
import { Table } from './data/Table/Table.js';
import { Alert } from './feedback/Alert/Alert.js';
import { Badge } from './feedback/Badge/Badge.js';
import { Progress } from './feedback/Progress/Progress.js';
import { Spinner } from './feedback/Spinner/Spinner.js';
import { ToastProvider } from './feedback/ToastProvider/ToastProvider.js';
import { Checkbox } from './fields/Checkbox/Checkbox.js';
import { Combobox } from './fields/Combobox/Combobox.js';
import { DateField } from './fields/DateField/DateField.js';
import { NumberField } from './fields/NumberField/NumberField.js';
import { RadioGroup } from './fields/RadioGroup/RadioGroup.js';
import { Select } from './fields/Select/Select.js';
import { Switch } from './fields/Switch/Switch.js';
import { TextField } from './fields/TextField/TextField.js';
import { ErrorSummary } from './form/ErrorSummary/ErrorSummary.js';
import { Field } from './form/Field/Field.js';
import { Form } from './form/Form/Form.js';
import { Card } from './layout/Card/Card.js';
import { EmptyState } from './layout/EmptyState/EmptyState.js';
import { Grid } from './layout/Grid/Grid.js';
import { Heading } from './layout/Heading/Heading.js';
import { PageHeader } from './layout/PageHeader/PageHeader.js';
import { Stack } from './layout/Stack/Stack.js';
import { Text } from './layout/Text/Text.js';
import { Pagination } from './navigation/Pagination/Pagination.js';
import { Tabs } from './navigation/Tabs/Tabs.js';
import { Dialog } from './overlays/Dialog/Dialog.js';
import { Menu } from './overlays/Menu/Menu.js';
import { Popover } from './overlays/Popover/Popover.js';
import './styles/index.css';

/** The reference adapter: pass to `UiProvider components={tailwindComponents}`. */
export const tailwindComponents: UiComponents = {
  Button,
  Link,
  TextField,
  NumberField,
  Select,
  Checkbox,
  Switch,
  RadioGroup,
  DateField,
  Combobox,
  Form,
  Field,
  ErrorSummary,
  Dialog,
  Popover,
  Menu,
  Tabs,
  Pagination,
  Table,
  DescriptionList,
  Spinner,
  Progress,
  Alert,
  Badge,
  ToastProvider,
  Stack,
  Grid,
  Card,
  Heading,
  Text,
  EmptyState,
  PageHeader,
};

export { visiblePages } from './navigation/Pagination/Pagination.js';
