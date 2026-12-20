import type { UiComponents } from '@moderato-dev/ui-contracts';
import { Button, Link } from './components/actions.js';
import { DescriptionList, Table } from './components/data.js';
import { Alert, Badge, Progress, Spinner, ToastProvider } from './components/feedback.js';
import {
  Checkbox,
  Combobox,
  DateField,
  Field,
  NumberField,
  RadioGroup,
  Select,
  Switch,
  TextField,
} from './components/fields.js';
import { ErrorSummary, Form } from './components/form.js';
import { Card, EmptyState, Grid, Heading, PageHeader, Stack, Text } from './components/layout.js';
import { Pagination, Tabs } from './components/navigation.js';
import { Dialog, Menu, Popover } from './components/overlays.js';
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

export { visiblePages } from './components/navigation.js';
